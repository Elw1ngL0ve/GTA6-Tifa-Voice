//! Independent 20 ms PCM16 packets. Tables are constructed once, outside playback.
#[path = "voice_compact_model.rs"]
mod model;
#[path = "voice_codec.rs"]
pub mod v2;
use model::{FREQ, PHASE};
pub const N: usize = 16;
pub const TILE: usize = 32;
pub const PAD: usize = 1;
pub use model::{DROP, LEVEL};
#[inline(always)]
pub fn coef(taps: &[i16; N], i: usize) -> i16 {
    let a = &model::COEF[i];
    let mut s = a[0] as i32 * 256;
    for j in 0..i {
        s = s.wrapping_add(taps[j] as i32 * a[j + 1] as i32);
    }
    ((s.wrapping_add(512 << DROP[i])) >> (10 + DROP[i])) as i16
}
pub const L: u64 = 1 << 31;
pub const MAGIC: &[u8; 8] = b"TIFAVC03";
pub const ENTRY: usize = 16;
pub const BUCKETS: usize = 65536;
pub const DIR: usize = 4 * (BUCKETS + 1);
pub fn index_len(entries: usize) -> Option<usize> {
    entries.checked_mul(ENTRY)?.checked_add(DIR)
}
// Top 16 key bits select a contiguous range. The remaining 48 bits,
// the complete 32-bit tag and the address are stored in each record.
#[inline]
pub fn find(index: &[u8], limit: u64, key: u64, tag: u32) -> Option<(u64, usize)> {
    let (dir, body) = index.split_at_checked(DIR)?;
    let off = (key >> 48) as usize * 4;
    let begin = u32::from_le_bytes(dir[off..off + 4].try_into().ok()?) as usize;
    let end = u32::from_le_bytes(dir[off + 4..off + 8].try_into().ok()?) as usize;
    let rows = body.as_chunks::<ENTRY>().0.get(begin..end)?;
    let n = rows
        .binary_search_by_key(&(key & 0xffff_ffff_ffff, tag), |r| {
            let k = u64::from_le_bytes(r[..8].try_into().unwrap()) & 0xffff_ffff_ffff;
            let t = u32::from_le_bytes(r[6..10].try_into().unwrap());
            (k, t)
        })
        .ok()?;
    let row = rows.get(n)?;
    let pos = u32::from_le_bytes(row[10..14].try_into().ok()?) as u64;
    let size = u16::from_le_bytes(row[14..16].try_into().ok()?) as usize;
    (pos >= 64 && (2..=1920).contains(&size) && pos + size as u64 <= limit).then_some((pos, size))
}
pub struct Tables {
    pub enc: [[(u32, u32); 32]; 24],
    lut: Vec<[u32; 2048]>,
}
impl Tables {
    pub fn new() -> Self {
        let mut t = Self {
            enc: [[(0, 0); 32]; 24],
            lut: vec![[0; 2048]; 24],
        };
        for (ctx, row) in FREQ.iter().enumerate() {
            let mut b = 0;
            for (z, &f) in row.iter().enumerate() {
                let f = f as u32;
                t.enc[ctx][z] = (f, b);
                for i in 0..f {
                    t.lut[ctx][(b + i) as usize] = z as u32 | (f << 16) | (i << 5);
                }
                b += f;
            }
            assert_eq!(b, 2048);
        }
        t
    }
}
#[inline(always)]
pub fn dot<const K: usize>(x: &[i16], y: &[i16; K]) -> i32 {
    let mut s = 0i32;
    let x = &x[..K];
    for j in 0..K {
        s = s.wrapping_add((x[j] as i32) * (y[j] as i32));
    }
    s
}
#[inline(always)]
pub fn scale(id: u8) -> (usize, u32) {
    if id < 12 {
        (id as usize, 0)
    } else {
        (12 + (id as usize & 3), (id as u32 - 8) >> 2)
    }
}
#[cfg(all(target_arch = "x86_64", target_feature = "avx2"))]
mod vector {
    use std::arch::x86_64::*;
    #[inline(always)]
    fn sum4(x: __m128i) -> i32 {
        // SAFETY: all instructions are supported by this AVX2 build.
        unsafe {
            let y = _mm_add_epi32(x, _mm_shuffle_epi32::<0x4e>(x));
            _mm_cvtsi128_si32(_mm_add_epi32(y, _mm_shuffle_epi32::<0xb1>(y)))
        }
    }
    #[inline(always)]
    pub fn phase_dot(x: &[i16; 32], t: &[i16; 32]) -> i32 {
        // SAFETY: each read covers precisely one half of a 32-element array.
        unsafe {
            let a = _mm256_madd_epi16(
                _mm256_loadu_si256(x.as_ptr().cast()),
                _mm256_loadu_si256(t.as_ptr().cast()),
            );
            let b = _mm256_madd_epi16(
                _mm256_loadu_si256(x.as_ptr().add(16).cast()),
                _mm256_loadu_si256(t.as_ptr().add(16).cast()),
            );
            let v = _mm256_add_epi32(a, b);
            sum4(_mm_add_epi32(
                _mm256_extracti128_si256::<1>(v),
                _mm256_castsi256_si128(v),
            ))
        }
    }
    // Keep the sliding predictor in registers. A full vector read after
    // each individual 16-bit store would otherwise stall the next sample.
    pub struct Past {
        lo: __m128i,
        hi: __m128i,
        a: __m128i,
        b: __m128i,
    }
    impl Past {
        #[inline(always)]
        pub fn new(t: &[i16; 16]) -> Self {
            // SAFETY: the two unaligned reads cover exactly 16 coefficients.
            unsafe {
                Self {
                    lo: _mm_setzero_si128(),
                    hi: _mm_setzero_si128(),
                    a: _mm_loadu_si128(t.as_ptr().cast()),
                    b: _mm_loadu_si128(t.as_ptr().add(8).cast()),
                }
            }
        }
        #[inline(always)]
        pub fn predict(&self) -> i16 {
            // SAFETY: register-only arithmetic. All additions wrap modulo 2^32.
            unsafe {
                let x = _mm_add_epi32(
                    _mm_madd_epi16(self.lo, self.a),
                    _mm_madd_epi16(self.hi, self.b),
                );
                (sum4(x).wrapping_add(128) >> 8) as i16
            }
        }
        #[inline(always)]
        pub fn insert(&mut self, value: i16) {
            // SAFETY: the shifts and lane selector are compile-time constants.
            unsafe {
                self.lo = _mm_alignr_epi8::<2>(self.hi, self.lo);
                self.hi = _mm_insert_epi16::<7>(_mm_srli_si128::<2>(self.hi), value as i32);
            }
        }
    }
}
#[inline(always)]
pub fn phase(q: &[i16; 640], i: usize) -> (i16, i16, usize, u32) {
    if i >= 8 && i < 312 {
        #[cfg(all(target_arch = "x86_64", target_feature = "avx2"))]
        let s = vector::phase_dot(q[2 * i - 14..2 * i + 18].try_into().unwrap(), &PHASE[8]);
        #[cfg(not(all(target_arch = "x86_64", target_feature = "avx2")))]
        let s = dot(&q[2 * i - 14..], &PHASE[8]);
        let p = (s.wrapping_add(16384) >> 15) as i16;
        let f = s.wrapping_sub((p as i32) << 15) as i16;
        (
            p,
            f >> 15,
            16 + ((f.unsigned_abs() as usize >> 11).min(7)),
            0,
        )
    } else {
        const EDGE: [u8; 17] = [32, 26, 22, 17, 13, 9, 7, 7, 0, 7, 8, 10, 14, 19, 23, 28, 36];
        let (pos, id) = if i < 8 { (0, i) } else { (608, i - 303) };
        let (ctx, k) = scale(EDGE[id]);
        let p = (dot(&q[pos..], &PHASE[id]).wrapping_add(8192) >> 14) as i16;
        (p, 0, ctx, k)
    }
}
#[inline(always)]
pub fn predict(q: &[i16], i: usize, taps: &[i16; N], shift: u32) -> i16 {
    if i >= N {
        (dot(&q[i - N..i], taps).wrapping_add(1 << (shift - 1)) >> shift) as i16
    } else if i >= 2 {
        q[i - 1].wrapping_mul(2).wrapping_sub(q[i - 2])
    } else if i == 1 {
        q[0]
    } else {
        0
    }
}
struct Reader<'a> {
    s: u64,
    data: &'a [u8],
}
impl Reader<'_> {
    #[inline(always)]
    fn get(&mut self, t: &Tables, ctx: usize, k: u32) -> Option<i16> {
        let val = t.lut[ctx][self.s as usize & 2047];
        let sym = val & 31;
        let v = (self.s >> 11) * (val >> 16) as u64 + ((val >> 5) & 2047) as u64;
        let k = if sym == 31 { 16 } else { k };
        let z = ((sym << k) | ((v as u32) & ((1 << k) - 1))) as u16;
        self.s = v >> k;
        if self.s < L {
            let (rest, end) = self.data.split_last_chunk::<4>()?;
            self.data = rest;
            self.s = (self.s << 32) | u32::from_le_bytes(*end) as u64;
        }
        Some(((z >> 1) as i16) ^ -((z & 1) as i16))
    }
}
pub fn decode(src: &[u8], out: &mut [i16; 960], t: &Tables) -> Option<()> {
    if src.len() == 2 || src.len() == 1920 || *src.first()? < 128 {
        return v2::decode(src, out);
    }
    if src.len() > 1920 || (src[0] > 132 && !(136..=140).contains(&src[0])) {
        return None;
    }
    let bytes = 4 + (src[0] & 7) as usize;
    let (data, end) = src
        .get(PAD..)?
        .split_at_checked(src.len().checked_sub(PAD + bytes)?)?;
    let mut buf = [0u8; 8];
    buf[..bytes].copy_from_slice(end);
    let mut r = Reader {
        s: u64::from_le_bytes(buf),
        data,
    };
    if r.s < L || r.s >= 1 << 63 {
        return None;
    }
    let mut taps = [0i16; N];
    for i in 0..N {
        let (c, b) = scale(LEVEL[i]);
        taps[i] = coef(&taps, i).wrapping_add(r.get(t, c, b)?) << DROP[i];
    }
    if src[0] >= 136 {
        read_samples(&mut r, t, &taps, out)?;
        return (r.s == L && r.data.is_empty()).then_some(());
    }
    let mut q = [0i16; 640];
    read_samples(&mut r, t, &taps, &mut q)?;
    for i in 0..320 {
        let (p, mask, ctx, k) = phase(&q, i);
        let e = p.wrapping_add((r.get(t, ctx, k)? ^ mask).wrapping_sub(mask));
        let b = q[2 * i + 1].wrapping_sub(e >> 1);
        out[i * 3] = q[2 * i];
        out[i * 3 + 1] = b;
        out[i * 3 + 2] = b.wrapping_add(e);
    }
    (r.s == L && r.data.is_empty()).then_some(())
}

#[inline(always)]
fn read_samples<const K: usize>(
    r: &mut Reader<'_>,
    t: &Tables,
    taps: &[i16; N],
    q: &mut [i16; K],
) -> Option<()> {
    #[cfg(all(target_arch = "x86_64", target_feature = "avx2"))]
    let mut past = vector::Past::new(taps);
    let mut id = 36i16;
    for tile in 0..K / TILE {
        let (c, b) = if tile == 0 { scale(21) } else { scale(11) };
        id = id.checked_add(r.get(t, c, b)?)?;
        if !(0..=67).contains(&id) {
            return None;
        }
        let (c, b) = scale(id as u8);
        if tile == 0 {
            for i in 0..N {
                let (ctx, k) = match i {
                    0 => scale(50),
                    1 => scale(43),
                    _ => (c, b),
                };
                q[i] = predict(q, i, taps, 8).wrapping_add(r.get(t, ctx, k)?);
                #[cfg(all(target_arch = "x86_64", target_feature = "avx2"))]
                past.insert(q[i]);
            }
        }
        for i in (tile * TILE).max(N)..(tile + 1) * TILE {
            #[cfg(all(target_arch = "x86_64", target_feature = "avx2"))]
            let p = past.predict();
            #[cfg(not(all(target_arch = "x86_64", target_feature = "avx2")))]
            let p = predict(q, i, taps, 8);
            q[i] = p.wrapping_add(r.get(t, c, b)?);
            #[cfg(all(target_arch = "x86_64", target_feature = "avx2"))]
            past.insert(q[i]);
        }
    }
    Some(())
}
