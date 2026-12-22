//! The private ID04 trial has the same recordings in a different order.
//! Reuse the public patch's literal bytes and give it a second copy list.
#[path = "../../core/crates/larp-opus/src/voice_en.rs"]
mod voice_en;
use std::fs;
fn read4(s: &[u8]) -> usize {
    u32::from_le_bytes(s[..4].try_into().unwrap()) as usize
}
fn read8(s: &[u8]) -> usize {
    u64::from_le_bytes(s[..8].try_into().unwrap()) as usize
}
fn push(runs: &mut Vec<(u32, u32)>, p: usize, n: usize) {
    if let Some((prev, count)) = runs.last_mut() {
        if (*prev == 0 && p == 0) || (*prev != 0 && (*prev + *count) as usize == p) {
            *count += n as u32;
            return;
        }
    }
    runs.push((u32::try_from(p).unwrap(), u32::try_from(n).unwrap()))
}
fn main() -> std::io::Result<()> {
    let dir = std::env::current_exe()?.parent().unwrap().to_path_buf();
    let a = fs::read(std::env::args_os().nth(1).unwrap())?;
    let b = fs::read(dir.join("TifaEN.voice"))?;
    let patch = fs::read(dir.join("Tracks.bin"))?;
    assert_eq!(&a[..8], b"TIFAID04");
    assert_eq!(&b[..8], b"TIFAID05");
    assert_eq!(&patch[..8], b"TIFAUP02");
    assert_eq!(&a[8..40], &b[8..40]);
    let table = read8(&b[40..]);
    let index = voice_en::tracks::unpack(&b[..64], &b[table..])?;
    let old = &a[read8(&a[48..])..read8(&a[56..])];
    let new = &index[read8(&b[48..]) - table..read8(&b[56..]) - table];
    assert_eq!(old.len(), new.len());
    let count = read8(&patch[24..]);
    let mut steps = patch[96..96 + count * 8].chunks_exact(8);
    let mut runs = Vec::new();
    let (mut pos, mut stop, mut literal) = (64usize, 64usize, false);
    for (x, y) in old.chunks_exact(28).zip(new.chunks_exact(28)) {
        assert!(x[..16] == y[..16] && x[24..] == y[24..]);
        let addr = read8(&y[16..]);
        if addr >> 11 < pos {
            continue;
        }
        assert_eq!(addr >> 11, pos);
        if pos == stop {
            let next = steps.next().unwrap();
            literal = read4(next) == 0;
            stop += read4(&next[4..]);
        }
        let n = addr & 2047;
        assert!(pos + n <= stop);
        if literal {
            push(&mut runs, 0, n)
        } else {
            let p = read8(&x[16..]) >> 11;
            assert!(a[p..p + n] == b[pos..pos + n]);
            push(&mut runs, p, n);
        }
        pos += n;
    }
    assert_eq!(pos, table);
    push(&mut runs, 0, b.len() - pos);
    let mut out = Vec::new();
    let (mut offset, mut raw) = (64usize, 96 + count * 8);
    for &(p, n) in &runs {
        let src = if p == 0 {
            let x = &patch[raw..];
            raw += n as usize;
            x
        } else {
            &a[p as usize..]
        };
        assert!(src[..n as usize] == b[offset..offset + n as usize]);
        offset += n as usize;
        out.extend(p.to_le_bytes());
        out.extend(n.to_le_bytes());
    }
    assert!(raw == patch.len() && offset == b.len());
    println!(
        "Local trial copy list {} segments, exact output {} bytes",
        runs.len(),
        offset
    );
    fs::write(dir.join("trial.map"), out)
}
