//! Build a data-only update. The base payload and every original lookup stay intact.
#[path = "../../core/crates/larp-opus/src/voice_compact.rs"]
mod codec;
mod encoder;
use codec::{BUCKETS, DIR, ENTRY, MAGIC, Tables};
use std::collections::{HashMap, HashSet};
use std::fs::{self,File};
use std::io::{BufReader, BufWriter, Read, Seek, SeekFrom, Write};
use std::path::{Path,PathBuf};
use std::thread;
type Result<T> = std::result::Result<T, Box<dyn std::error::Error>>;
type Key=(u64,u32);
type Record=(Key,u32,u16);
fn u64le(b:&[u8])->u64 {u64::from_le_bytes(b[..8].try_into().unwrap())}
fn u32le(b:&[u8])->u32 {u32::from_le_bytes(b[..4].try_into().unwrap())}
fn key(b:&[u8])->Key {(u64le(b),u32le(&b[8..]))}
const WIDTH:usize=16+1920;
fn exclude_shared(archive:&Path, spans:&Path, freq:&mut HashMap<Key,usize>)->Result<()> {
    // Only a packet-identical repeat can cause cross-talk in an unrelated
    // bank. Inspect encoded pages directly, without materializing music PCM.
    let mut f=BufReader::with_capacity(4<<20,File::open(archive)?);
    let mut at=0;
    let mut pages=0u64;
    let mut shared=0;
    let mut packet=[0u8;2048];
    for r in fs::read(spans)?.chunks_exact(16) {
        let pos=u64le(r);
        f.seek_relative(pos as i64-at as i64)?;
        let mut left=u64le(&r[8..]);
        at=pos+left;
        while left>0 {
            let n=left.min(2048) as usize;
            left-=n as u64;
            f.read_exact(&mut packet[..n])?;
            pages+=1;
            let mut input=&packet[..n];
            while input.len()>=2 {
                let size=u16::from_le_bytes([input[0],input[1]]) as usize;
                if size==0 || size>1275 || size+2>input.len(){ break; }
                let pkt=&input[2..size+2];
                input=&input[size+2..];
                if size<8 {continue;}
                let mut hash=0xcbf29ce484222325_u64 ^ size as u64;
                for &v in pkt {hash=(hash^u64::from(v)).wrapping_mul(0x100000001b3);}
                if let Some(value)=freq.get_mut(&(hash,u32le(&pkt[1..]))) {
                    if *value<=4 {*value=usize::MAX;shared+=1;}
                }
            }
        }
    }
    println!("shared archive {:?} pages={pages} extra keys excluded={shared}",archive.file_name());
    Ok(())
}
fn encode(path:&Path, tables:&Tables, old:&[u8], limit:u64, freq:&HashMap<Key,usize>) -> Vec<(Key,u32,Vec<u8>)>{
    let mut out=Vec::new();
    let mut packed=Vec::with_capacity(4096);
    let mut check=[0i16;960];
    for r in fs::read(path).unwrap().chunks_exact(WIDTH) {
        let id=key(r);
        if id.0==0 || freq[&id]>4 || codec::find(old,limit,id.0,id.1).is_some() {continue;}
        let pcm=std::array::from_fn(|i| i16::from_le_bytes([r[16+2*i],r[17+2*i]]));
        encoder::encode(&pcm,&mut packed,tables);
        let data=if packed.len()<1920 { &packed[..] } else { &r[16..] };
        assert!(codec::decode(data,&mut check,tables).is_some() && pcm==check, "PCM mismatch {path:?} {id:?}");
        out.push((id,u32le(&r[12..]),data.to_vec()));
    }
    out
}
fn main()->Result<()> {
    let args:Vec<_>=std::env::args_os().collect();
    let mut base=File::open(&args[1])?;
    let work=Path::new(&args[2]);
    let mut head=[0u8;64];
    base.read_exact(&mut head)?;
    assert_eq!(&head[..8],MAGIC);
    let limit=u64le(&head[48..]);
    let n=u64le(&head[24..]) as usize;
    let lines=u64le(&head[32..]);
    base.seek(SeekFrom::Start(limit))?;
    let mut old=Vec::new();
    base.read_to_end(&mut old)?;
    assert_eq!(Some(old.len()),codec::index_len(n));
    let mut entries:Vec<Record>=Vec::with_capacity(n+700000);
    for bucket in 0..BUCKETS {
        let l=u32le(&old[4*bucket..]) as usize;
        let h=u32le(&old[4*bucket+4..]) as usize;
        for r in old[DIR+ENTRY*l..DIR+ENTRY*h].chunks_exact(ENTRY) {
            let id=(((bucket as u64)<<48)|(u64le(r)&0xffff_ffff_ffff),u32le(&r[6..]));
            entries.push((id,u32le(&r[10..]),u16::from_le_bytes([r[14],r[15]])));
        }
    }
    assert_eq!(entries.len(),n);
    let paths:Vec<PathBuf>=fs::read_to_string(work.join("include.txt"))?.lines().map(|name| work.join(format!("{name}.frames"))).collect();
    let mut freq=HashMap::new();
    for p in &paths {
        let buf=fs::read(p)?;
        assert!(buf.len()>0 && buf.len()%WIDTH==0);
        for r in buf.chunks_exact(WIDTH) {*freq.entry(key(r)).or_insert(0usize)+=1;}
    }
    // The full-story census rejects replacements that would also affect an
    // unselected channel or a turn belonging to another actor.
    let blocked=fs::read(work.join("exclude.bin"))?;
    assert_eq!(blocked.len()%12,0);
    for r in blocked.chunks_exact(12) {freq.insert(key(r),usize::MAX);}
    for pair in args[3..].chunks_exact(2) {
        exclude_shared(Path::new(&pair[0]),Path::new(&pair[1]),&mut freq)?;
    }
    let mut output=BufWriter::new(File::create(work.join("StoryFix.bin"))?);
    output.write_all(&head)?;
    let mut unique=HashSet::new();
    let mut offset=limit;
    let mut tracks=0;
    let tables=&Tables::new();
    let mut selected=BufWriter::new(File::create(work.join("tracks.tsv"))?);
    for batch in paths.chunks(8) {
        let data=thread::scope(|scope| {
            let jobs:Vec<_>=batch.iter().map(|path|scope.spawn(||encode(path,tables,&old,limit,&freq))).collect();
            jobs.into_iter().map(|job|job.join().unwrap()).collect::<Vec<_>>()
        });
        for (p,rows) in batch.iter().zip(data) {
            let mut used=Vec::new();
            for (id,ordinal,audio) in rows {
                if !unique.insert(id) {continue;}
                entries.push((id,u32::try_from(offset)?,u16::try_from(audio.len())?));
                output.write_all(&audio)?;
                offset+=audio.len() as u64;
                used.extend_from_slice(&ordinal.to_le_bytes());
            }
            if !used.is_empty() {
                tracks+=1;
                writeln!(selected,"{}\t{}",p.file_stem().unwrap().to_str().unwrap(),used.len()/4)?;
                fs::write(p.with_extension("accepted"),used)?;
            }
        }
    }
    selected.flush()?;
    let added=entries.len()-n;
    assert!(added>0 && offset<=u32::MAX as u64);
    entries.sort_unstable_by_key(|r|r.0);
    assert!(entries.windows(2).all(|w|w[0].0<w[1].0));
    let mut index=vec![0u8;codec::index_len(entries.len()).unwrap()];
    let mut bucket=0;
    for (i,&((hash,tag),at,size)) in entries.iter().enumerate() {
        while bucket<=(hash>>48) as usize {
            index[bucket*4..bucket*4+4].copy_from_slice(&(i as u32).to_le_bytes());
            bucket+=1;
        }
        let row=&mut index[DIR+i*ENTRY..][..ENTRY];
        row[..6].copy_from_slice(&hash.to_le_bytes()[..6]);
        row[6..10].copy_from_slice(&tag.to_le_bytes());
        row[10..14].copy_from_slice(&at.to_le_bytes());
        row[14..].copy_from_slice(&size.to_le_bytes());
    }
    for k in bucket..=BUCKETS {index[k*4..k*4+4].copy_from_slice(&(entries.len() as u32).to_le_bytes());}
    for &((hash,tag),at,len) in &entries {
        assert_eq!(codec::find(&index,offset,hash,tag),Some((at as u64,len as usize)));
    }
    let slots=u64le(&head[16..])+added as u64;
    let samples=u64le(&head[40..])+added as u64*960;
    let len=entries.len() as u64;
    assert!(slots<=12_000_000 && len<=slots);
    for (v,out) in [slots,len,lines+tracks,samples,offset,len].iter().zip(head[16..].chunks_exact_mut(8)) {
        out.copy_from_slice(&v.to_le_bytes());
    }
    output.write_all(&index)?;
    output.seek(SeekFrom::Start(0))?;
    output.write_all(&head)?;
    output.flush()?;
    println!("base={n} added={added} new_streams={tracks} exact_pcm={} verified_keys={len} bytes={}",added*960,offset+index.len() as u64);
    Ok(())
}
