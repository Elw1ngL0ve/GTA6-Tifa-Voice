use crate::codec::*;
fn fit(q: &[i16]) -> ([i16; N], u32) {
    // Covariance of the N preceding samples and the predicted sample.
    let mut c = [[0.0f64; N + 1]; N + 1];
    for j in 0..=N {
        let mut s = 0i64;
        for i in 0..q.len() - N {
            s += q[i] as i64 * q[i + j] as i64;
        }
        c[0][j] = s as f64;
        for i in 1..=N - j {
            s += q[q.len() - N + i - 1] as i64 * q[q.len() - N + i + j - 1] as i64
                - q[i - 1] as i64 * q[i + j - 1] as i64;
            c[i][i + j] = s as f64;
        }
    }
    solve(c)
}
// Eliminate the latest sample first. Solve the early coefficients on
// a coarse grid, then compensate the quantization in the later ones.
fn solve(mut c: [[f64; N + 1]; N + 1]) -> ([i16; N], u32) {
    for j in (0..N).rev() {
        let inv = 1. / (c[j][j] + 1.);
        for i in 0..j {
            let f = c[i][j] * inv;
            for k in i..j {
                c[i][k] -= f * c[k][j];
            }
            c[i][N] -= f * c[j][N];
        }
        c[j][j] = inv;
    }
    let mut taps = [0i16; N];
    for j in 0..N {
        let mut s = c[j][N] * 256.;
        for k in 0..j {
            s -= taps[k] as f64 * c[k][j];
        }
        let step = (1 << DROP[j]) as f64;
        taps[j] = ((s * c[j][j] / step).round() * step).clamp(-16384., 16384.) as i16;
    }
    (taps, 8)
}
struct Writer<'a> {
    s: u64,
    data: &'a mut Vec<u8>,
}
impl Writer<'_> {
    #[inline(always)]
    fn put(&mut self, t: &Tables, ctx: usize, k: u32, d: i16) {
        let z = (((d as u16) << 1) ^ ((d >> 15) as u16)) as u32;
        let h = z >> k;
        let (sym, k) = if h >= 31 || (ctx >= 16 && h >= 7) {
            (31, 16)
        } else {
            (h as usize, k)
        };
        let (f, b) = t.enc[ctx][sym];
        if self.s >= (f as u64) << (52 - k) {
            self.data.extend_from_slice(&(self.s as u32).to_le_bytes());
            self.s >>= 32;
        }
        let v = (self.s << k) | ((z & ((1 << k) - 1)) as u64);
        self.s = ((v / f as u64) << 11) + v % f as u64 + b as u64;
    }
}
fn sigma(s: f64) -> u8 {
    if s >= 1.3 {
        return (6. + 4. * s.log2()).round().clamp(8., 67.) as u8;
    }
    [0.196, 0.277, 0.371, 0.491, 0.635, 0.805, 1.008, 1.262]
        .iter()
        .take_while(|&&x| x < s)
        .count() as u8
}
pub fn encode(pcm: &[i16; 960], data: &mut Vec<u8>, t: &Tables) -> usize {
    let mut q = [0i16; 640];
    for i in 0..320 {
        let [a, b, c] = [pcm[3 * i], pcm[3 * i + 1], pcm[3 * i + 2]];
        q[2 * i] = a;
        q[2 * i + 1] = b.wrapping_add(c.wrapping_sub(b) >> 1);
    }
    encode_mode(&q, Some(pcm), data, t)
}
// Full-rate scenes include music and effects extending above the RVC band.
// Select the full-rate predictor per 20 ms block at encode time.
pub fn wide(pcm: &[i16; 960], data: &mut Vec<u8>, t: &Tables) {
    encode_mode(pcm, None, data, t);
}
fn encode_mode(q: &[i16], original: Option<&[i16; 960]>, data: &mut Vec<u8>, t: &Tables) -> usize {
    let (taps, shift) = fit(q);
    let nt = q.len() / TILE;
    data.clear();
    data.resize(PAD, 0);
    let mut errors = [0i16; 960];
    let mut ids_buf = [0u8; 960 / TILE];
    let ids = &mut ids_buf[..nt];
    analyze(q, &taps, shift, &mut errors, ids);
    // Balance quiet/loud regions off-line. Playback always uses just one
    // 16-tap predictor even when the encoder refines it a second time.
    let taps = if ids.iter().max().unwrap() - ids.iter().min().unwrap() >= 5 {
        let mut c = [[0f64; N + 1]; N + 1];
        for tile in 0..nt {
            let lo = (tile * TILE).max(N);
            let hi = (tile + 1) * TILE;
            let mut sum = 0i64;
            for &e in &errors[lo..hi] {
                sum += e as i64 * e as i64;
            }
            let weight = 1. / (1. + sum as f64 / (hi - lo) as f64);
            for lag in 0..=N {
                let mut s = 0i64;
                for i in lo - N..hi - N {
                    s += q[i] as i64 * q[i + lag] as i64;
                }
                c[0][lag] += s as f64 * weight;
                for j in 1..=N - lag {
                    let a = lo - N + j - 1;
                    let b = hi - N + j - 1;
                    s += q[b] as i64 * q[b + lag] as i64 - q[a] as i64 * q[a + lag] as i64;
                    c[j][j + lag] += s as f64 * weight;
                }
            }
        }
        let (next, _) = solve(c);
        let mut diff = [0i16; 960];
        let mut levels_buf = [0u8; 960 / TILE];
        let levels = &mut levels_buf[..nt];
        analyze(q, &next, shift, &mut diff, levels);
        if levels.iter().map(|&x| x as u32).sum::<u32>()
            < ids.iter().map(|&x| x as u32).sum::<u32>()
        {
            ids.copy_from_slice(levels);
            errors = diff;
            next
        } else {
            taps
        }
    } else {
        taps
    };
    let mut r = Writer { s: L, data };
    if let Some(pcm) = original {
        let base: &[i16; 640] = q.try_into().unwrap();
        for i in (0..320).rev() {
            let (p, mask, c, k) = phase(base, i);
            let d = pcm[3 * i + 2].wrapping_sub(pcm[3 * i + 1]).wrapping_sub(p);
            r.put(t, c, k, (d ^ mask).wrapping_sub(mask));
        }
    }
    let edge_bytes = r.data.len() - PAD;
    for tile in (0..nt).rev() {
        let (c, b) = scale(ids[tile]);
        for i in (tile * TILE..(tile + 1) * TILE).rev() {
            let (ctx, k) = match i {
                0 => scale(50),
                1 => scale(43),
                _ => (c, b),
            };
            r.put(t, ctx, k, errors[i]);
        }
        let (c, b, prev) = if tile == 0 {
            (scale(21).0, scale(21).1, 36)
        } else {
            (scale(11).0, 0, ids[tile - 1])
        };
        r.put(t, c, b, ids[tile] as i16 - prev as i16);
    }
    for i in (0..N).rev() {
        let (c, b) = scale(LEVEL[i]);
        r.put(t, c, b, (taps[i] >> DROP[i]).wrapping_sub(coef(&taps, i)));
    }
    let len = (64 - r.s.leading_zeros() as usize).div_ceil(8);
    r.data[0] = (if original.is_none() { 136 } else { 128 }) + (len - 4) as u8;
    r.data.extend_from_slice(&r.s.to_le_bytes()[..len]);
    edge_bytes
}
fn analyze(q: &[i16], taps: &[i16; N], shift: u32, errors: &mut [i16; 960], ids: &mut [u8]) {
    for tile in 0..ids.len() {
        let mut sq = 0i64;
        for i in tile * TILE..(tile + 1) * TILE {
            let e = q[i].wrapping_sub(predict(q, i, taps, shift));
            errors[i] = e;
            if i >= 2 {
                sq += e as i64 * e as i64;
            }
        }
        ids[tile] =
            sigma((sq as f64 / (TILE - if tile == 0 { 2 } else { 0 }) as f64).sqrt() * 0.985);
    }
}
