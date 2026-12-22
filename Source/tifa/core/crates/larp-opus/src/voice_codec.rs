// Shared between the offline packer and the player. Each packet is independent.
pub const FRAME: usize = 960;
pub const RAW: usize = 2 * FRAME;
pub const TILE: usize = 60;
pub const ORDER: usize = 16;
pub const PREFIX: usize = 1 + FRAME / TILE / 2;
pub const SHIFT: u32 = 12;
pub const LENGTH_BITS: u32 = 11;
pub const LENGTH_MASK: u64 = (1 << LENGTH_BITS) - 1;

#[inline]
pub fn predict(samples: &[i16], taps: &[i16]) -> i16 {
    let mut sum = 1i64 << (SHIFT - 1);
    for (&x, &a) in samples.iter().rev().zip(taps) {
        sum += i64::from(x) * i64::from(a);
    }
    (sum >> SHIFT) as i16
}

// Quotient in unary, then the k low bits. All bits in a byte are used LSB first.
fn next(data: &[u8], bit: &mut usize, k: u32) -> Option<i16> {
    let mut q = 0u32;
    loop {
        let skip = *bit & 7;
        let byte = *data.get(*bit / 8)? >> skip;
        if byte != 0 {
            let z = byte.trailing_zeros();
            *bit += z as usize + 1;
            q += z;
            break;
        }
        q += (8 - skip) as u32;
        *bit += 8 - skip;
    }
    if q > (65535 >> k) || *bit + k as usize > data.len() * 8 {
        return None;
    }
    let mut rem = 0u32;
    if k != 0 {
        let at = *bit / 8;
        let part = &data[at..];
        let word = u32::from(part[0])
            | (u32::from(part.get(1).copied().unwrap_or(0)) << 8)
            | (u32::from(part.get(2).copied().unwrap_or(0)) << 16);
        rem = (word >> (*bit & 7)) & ((1 << k) - 1);
        *bit += k as usize;
    }
    let n = (q << k) | rem;
    Some(((n >> 1) as i16) ^ -((n & 1) as i16))
}

#[inline]
fn unpack_i16(src: &[u8], out: &mut [i16]) {
    for (p, b) in out.iter_mut().zip(src.chunks_exact(2)) {
        *p = i16::from_le_bytes([b[0], b[1]]);
    }
}

pub fn decode(src: &[u8], out: &mut [i16; FRAME]) -> Option<()> {
    if src.len() == RAW {
        unpack_i16(src, out);
        return Some(());
    }
    if src.len() == 2 {
        out.fill(i16::from_le_bytes([src[0], src[1]]));
        return Some(());
    }
    let n = usize::from(*src.first()?);
    let start = PREFIX + 4 * n;
    if n > ORDER || src.len() < start || src.len() > RAW {
        return None;
    }
    let mut taps = [0i16; ORDER];
    unpack_i16(&src[PREFIX..PREFIX + 2*n], &mut taps[..n]);
    unpack_i16(&src[PREFIX + 2*n..start], &mut out[..n]);
    let data = &src[start..];
    let mut bit = 0;
    for t in 0..FRAME/TILE {
        let k = u32::from((src[1 + t/2] >> (4*(t%2))) & 15);
        for j in n.max(t*TILE)..(t+1)*TILE {
            let residual = next(data, &mut bit, k)?;
            let p = predict(&out[j-n..j], &taps[..n]);
            out[j] = p.wrapping_add(residual);
        }
    }
    (bit.div_ceil(8) == data.len()).then_some(())
}
