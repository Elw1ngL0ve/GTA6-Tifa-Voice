//! Build one compact bank and a common delta against the untouched
//! audio prefix shared by Voice 1.0.0 and 1.0.1. All sources read-only.
#[path = "../../core/crates/larp-opus/src/voice_compact.rs"]
mod codec;
mod encoder;
#[path = "../../core/crates/larp-opus/src/voice_en.rs"]
mod voice_en;
use std::collections::HashMap;
use std::fs::{self, File};
use std::hash::{DefaultHasher, Hasher};
use std::io::{BufWriter, Write};
use std::path::Path;
use std::time::Instant;
type Result<T> = std::result::Result<T, Box<dyn std::error::Error>>;
fn u32le(x: &[u8]) -> u32 {
    u32::from_le_bytes(x[..4].try_into().unwrap())
}
fn u64le(x: &[u8]) -> u64 {
    u64::from_le_bytes(x[..8].try_into().unwrap())
}
fn block<'a>(data: &'a [u8], fr: &[u8]) -> &'a [u8] {
    let a = u64le(&fr[16..]) as usize;
    &data[a >> 11..][..a & 2047]
}
fn p32(x: usize) -> u32 {
    u32::try_from(x).unwrap()
}
fn encode_dir(tracks: &[u8], frames: &[u8], routes: &[u8], limit: usize) -> Vec<u8> {
    let mut compact = Vec::with_capacity(frames.len());
    compact.extend_from_slice(tracks);
    let mut next = 64;
    let mut it = frames.chunks_exact(28);
    for tr in tracks.chunks_exact(40) {
        let mut prev = 0u32;
        let mut ordinal = 0u32;
        for _ in 0..u32le(&tr[24..]) {
            let row = it.next().unwrap();
            let pos = u32le(&row[12..]);
            let a = u64le(&row[16..]) as usize;
            let offset = a >> 11;
            let bytes = a & 2047;
            let raw = u32le(&row[24..]);
            let seq = raw & 0x7fffffff;
            let mut flags = bytes as u16 | ((raw >> 16) as u16 & 0x8000);
            if offset != next {
                flags |= 0x4000;
            }
            if seq != ordinal {
                flags |= 0x2000;
            }
            compact.extend_from_slice(&row[..12]);
            compact.extend(flags.to_le_bytes());
            let gap = pos.wrapping_sub(prev);
            if gap < 255 {
                compact.push(gap as u8)
            } else {
                compact.push(255);
                compact.extend(pos.to_le_bytes());
            }
            if seq != ordinal {
                compact.extend(seq.to_le_bytes());
            }
            if offset != next {
                assert!(offset + bytes <= next);
                compact.extend(p32(offset).to_le_bytes());
            } else {
                next += bytes;
            }
            prev = pos;
            ordinal = seq + 1;
        }
    }
    assert!(it.next().is_none() && next == limit);
    compact.extend_from_slice(&routes[..codec::DIR]);
    for entry in routes[codec::DIR..].chunks_exact(4) {
        assert_eq!(entry[3], 0);
        compact.extend_from_slice(&entry[..3]);
    }
    compact
}
#[derive(Default)]
struct Recipe {
    runs: Vec<(u32, u32)>,
    repeated: usize,
}
impl Recipe {
    fn add(&mut self, from: usize, bytes: usize) {
        if from > 0 {
            self.repeated += bytes
        }
        if let Some((pos, n)) = self.runs.last_mut() {
            if (from == 0 && *pos == 0) || (*pos != 0 && from == (*pos as usize + *n as usize)) {
                *n += p32(bytes);
                return;
            }
        }
        self.runs.push((p32(from), p32(bytes)));
    }
    fn write(&self, path: &Path, bank: &[u8], base: &[u8], prefix: usize) -> Result<()> {
        let mut f = BufWriter::with_capacity(4 << 20, File::create(path)?);
        f.write_all(b"TIFAUP02")?;
        for n in [bank.len(), prefix, self.runs.len()] {
            f.write_all(&(n as u64).to_le_bytes())?;
        }
        f.write_all(&bank[..64])?;
        for &(pos, n) in &self.runs {
            f.write_all(&pos.to_le_bytes())?;
            f.write_all(&n.to_le_bytes())?;
        }
        let mut cursor = 64;
        for &(pos, n) in &self.runs {
            let stop = cursor + n as usize;
            if pos == 0 {
                f.write_all(&bank[cursor..stop])?
            } else {
                let end = pos as usize + n as usize;
                assert!(pos >= 64 && end <= prefix);
                assert_eq!(&bank[cursor..stop], &base[pos as usize..end]);
            }
            cursor = stop;
        }
        assert_eq!(cursor, bank.len());
        f.flush()?;
        f.get_ref().sync_all()?;
        println!(
            "borrowed {} bytes from V3 audio prefix, {} runs, delta {}",
            self.repeated,
            self.runs.len(),
            path.metadata()?.len()
        );
        Ok(())
    }
}
fn main() -> Result<()> {
    let a: Vec<_> = std::env::args_os().collect();
    let dir = std::env::current_exe()?.parent().unwrap().to_path_buf();
    let source = fs::read(&a[1])?;
    let archive = fs::read(&a[2])?;
    let begin: usize = a[3].to_str().unwrap().parse()?;
    let base = &archive[begin..];
    assert_eq!(&source[..8], b"TIFAID04");
    assert_eq!(&base[..8], codec::MAGIC);
    let prefix = u64le(&base[48..]) as usize;
    let table = &base[prefix..][..codec::index_len(u64le(&base[24..]) as usize).unwrap()];
    let td = u64le(&source[40..]) as usize;
    let fd = u64le(&source[48..]) as usize;
    let rd = u64le(&source[56..]) as usize;
    let tracks = &source[td..fd];
    let mut frames = source[fd..rd].to_vec();
    let routes = &source[rd..];
    let mut output = Vec::with_capacity(source.len());
    output.extend_from_slice(&source[..64]);
    output[..8].copy_from_slice(voice_en::tracks::PACKED);
    let mut recipe = Recipe::default();
    let mut by_audio = HashMap::<u64, usize>::with_capacity(frames.len() / 28);
    let mut converted = 0;
    let mut identical = 0;
    let mut saved = 0;
    let mut wide = 0;
    let tab = codec::Tables::new();
    let mut before = [0i16; 960];
    let mut after = before;
    let mut encoded = Vec::new();
    let mut points = Vec::new();
    let start = Instant::now();
    for (ix, row) in frames.chunks_exact_mut(28).enumerate() {
        let orig = block(&source, row);
        let old = codec::find(table, prefix as u64, u64le(row), u32le(&row[8..]))
            .filter(|&(offset, n)| n == orig.len() && &base[offset as usize..][..n] == orig);
        codec::decode(orig, &mut before, &tab).expect("source decode");
        let mut chosen = orig;
        if old.is_none() && orig.len() > 2 {
            encoder::wide(&before, &mut encoded, &tab);
            if encoded.len() < orig.len() {
                wide += 1;
                saved += orig.len() - encoded.len();
                chosen = &encoded;
            }
        }
        let mut hash = DefaultHasher::new();
        hash.write(chosen);
        let k = hash.finish();
        let addr =
            match by_audio.get(&k).copied().filter(|&v| {
                v & 2047 == chosen.len() && &output[v >> 11..][..chosen.len()] == chosen
            }) {
                Some(v) => {
                    identical += chosen.len();
                    v
                }
                None => {
                    let v = (output.len() << 11) | chosen.len();
                    by_audio.insert(k, v);
                    recipe.add(old.map_or(0, |p| p.0 as usize), chosen.len());
                    output.extend_from_slice(chosen);
                    v
                }
            };
        row[16..24].copy_from_slice(&(addr as u64).to_le_bytes());
        codec::decode(block(&output, row), &mut after, &tab).expect("compact decode");
        assert!(before == after, "not lossless block {ix}");
        converted += 1;
        if ix % 107 == 31 {
            points.push(ix)
        }
        if converted % 500000 == 0 {
            println!(
                "frames {converted} bytes {} duplicate {identical} LPC {saved} in {:.1}s",
                output.len(),
                start.elapsed().as_secs_f64()
            );
        }
    }
    drop(by_audio);
    let offset = output.len();
    let packed = encode_dir(tracks, &frames, routes, offset);
    for (i, v) in [
        offset,
        offset + tracks.len(),
        offset + tracks.len() + frames.len(),
    ]
    .into_iter()
    .enumerate()
    {
        output[40 + 8 * i..48 + 8 * i].copy_from_slice(&(v as u64).to_le_bytes());
    }
    let t0 = Instant::now();
    let check = voice_en::tracks::unpack(&output[..64], &packed)?;
    let expand = t0.elapsed();
    assert!(
        &check[..tracks.len()] == tracks
            && &check[tracks.len()..][..frames.len()] == frames
            && &check[tracks.len() + frames.len()..] == routes
    );
    drop(check);
    recipe.add(0, packed.len());
    output.extend_from_slice(&packed);
    let mut times = [Vec::new(), Vec::new()];
    for (i, &j) in points.iter().enumerate() {
        let samples = [
            block(&source, &source[fd + 28 * j..]),
            block(&output, &frames[28 * j..]),
        ];
        for k in [i % 2, 1 - i % 2] {
            let sample = samples[k];
            std::hint::black_box(sample[0]);
            let start = Instant::now();
            codec::decode(std::hint::black_box(sample), &mut after, &tab).unwrap();
            std::hint::black_box(&after);
            times[k].push(start.elapsed().as_nanos() as usize);
        }
    }
    let stats = times.map(|mut a| {
        a.sort_unstable();
        [
            a.iter().sum::<usize>() / a.len(),
            a[a.len() / 2],
            a[a.len() * 95 / 100],
            a[a.len() * 99 / 100],
        ]
    });
    println!(
        "DECODE samples {} ns mean, median, p95, p99 {:?} dir expansion {:?}",
        points.len(),
        stats,
        expand
    );
    println!(
        "ID05 index {} from {}, {} frames, unique {} and {} LPC blocks, dedup {} wide saving {} total {}",
        packed.len(),
        source.len() - td,
        converted,
        output.len() - packed.len() - 64,
        wide,
        identical,
        saved,
        output.len()
    );
    let part = dir.join("bank.part");
    fs::write(&part, &output)?;
    fs::rename(part, dir.join("TifaEN.voice"))?;
    recipe.write(&dir.join("Tracks.bin"), &output, base, prefix)?;
    fs::write(
        dir.join("cost.json"),
        format!(
            "{{\"frames\":{converted},\"source_bytes\":{},\"target_bytes\":{},\"borrowed\":{},\"deduplicated\":{identical},\"audio_saved\":{saved},\"directory\":{},\"samples\":{},\"decode_ns\":{stats:?},\"expand_us\":{}}}",
            source.len(),
            output.len(),
            recipe.repeated,
            packed.len(),
            points.len(),
            expand.as_micros()
        ),
    )?;
    Ok(())
}
