"""Add the voice read callback to the VODKA storage implementation on Windows.

Run this file from a voice overlay merged into the public Tifa source tree.
"""
from pathlib import Path

root = Path(__file__).resolve().parents[2]
tail = Path("crates/larp-hle/src/modules/dstorage.rs")
marker = "    let done = fill(out);"
callback = """
    if option_env!("TIFA_VOICE_EN").is_some() {
        let name = if request.options & (ZLIB | BCPACK | MEMORY_SOURCE) == 0 && done.is_ok() {
            file_id(request).and_then(|f| f.basename()).unwrap_or("")
        } else { "" };
        larp_opus::observe_awc_read(name, request.offset, out);
    }"""
found = False
for folder in ("tifa/core", "optimized-current", "tifa/current"):
    source = root / folder / tail
    if not source.is_file():
        continue
    found = True
    text = source.read_text("utf-8")
    if "larp_opus::observe_awc_read(" in text:
        continue
    if text.count(marker) != 1:
        raise RuntimeError(f"Unsupported storage source in {folder}")
    source.write_text(text.replace(marker, marker + callback), encoding="utf-8")
    print("Enabled native voice track positions in", folder)
if not found:
    raise FileNotFoundError("Merge into a Tifa VODKA source tree first.")
