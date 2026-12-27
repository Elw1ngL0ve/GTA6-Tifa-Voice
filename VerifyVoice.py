# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline probe regression. Use only a trusted local downloader and local Tifa setup.
Requires Windows, Python 3.10+ and the matching GTA6-Tifa source tools directory.
No GUI, network, registry edits, game launch or live installation is used.
"""
import argparse
import gzip
import hashlib
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

def run(exe, setup, get_resources):
    count = 0
    with TemporaryDirectory(prefix="Voice-ID05-") as temp:
        work = Path(temp)
        menu, game, host = (work / d for d in ["启动器", "game", "runtime"])
        launcher = menu / "vodka-launcher.exe"
        config = menu / "launcher-config.json"
        bridge = host / "TifaBridge.exe"
        mod = host / "TifaMod"
        core = mod / "vodka.exe"
        plugin = game / "mods/tifa_native.dll"
        record = mod / "install.json"
        bank = mod / "TifaEN.voice"
        off = mod / "TifaEN.off"
        for d in (menu, mod, plugin.parent):
            d.mkdir(parents=True)
        launcher.write_bytes(b"launcher placeholder")
        state = dict(larpExe=str(bridge), gameDir=str(game))
        info = dict(config=str(config), menu=str(menu), game=str(game), launcher=str(launcher),
                    original=str(host/"vodka.exe"))
        def update():
            config.write_text(json.dumps(dict(paths=state)), encoding="utf-8")
            record.write_text(json.dumps(info), encoding="utf-8")
        def snapshot():
            return {str(f.relative_to(work)): (f.stat().st_size, f.stat().st_mtime_ns)
                    for f in work.rglob("*")}
        def probe(path, ok=True, voice="none", enabled=False):
            nonlocal count
            before = snapshot()
            r = subprocess.run([exe, "--probe", path], capture_output=True, timeout=15,
                               cwd=work, creationflags=subprocess.CREATE_NO_WINDOW)
            data = json.loads(r.stdout)
            if (snapshot() != before or data["ok"] != ok or r.returncode != int(not ok)
                    or ok and data != dict(ok=True,mode="mod",reader="ID05",bank=voice,active=enabled)):
                raise AssertionError((count, path.name, r.returncode, data))
            count += 1
        update()
        package = setup.read_bytes()
        resources = get_resources(package)
        bridge.write_bytes(resources["bridge"])
        plugin.write_bytes(resources["arm"])
        for name in ["core", "stable"]:
            data = gzip.decompress(resources[name])
            core.write_bytes(data)
            probe(launcher)
            probe(bridge)
            bank.write_bytes(b"TIFAID05sample")  # Header tests only, never install this.
            probe(launcher,voice="ID05",enabled=True)
            bank.rename(off)
            probe(bridge,voice="ID05")
            bank.write_bytes(b"other")
            probe(bridge,False)
            off.unlink()
            probe(bridge,voice="unknown",enabled=True)
            bank.unlink()
            # Same version with no reader signals, with misleading strings in overlay.
            core.write_bytes(data.replace(b"TIFAID05",b"XXXXXXXX")
                .replace(b"native AWC ID V5",b"x"*16) + b"native AWC ID V5 TIFAID05")
            probe(bridge,False)
            core.write_bytes(data)
            probe(bridge)
        saved = info["launcher"]
        info["launcher"] = str(menu/"other.exe")
        update()
        probe(launcher,False)
        info["launcher"] = saved
        state["gameDir"] = str(menu)
        update()
        probe(bridge,False)
        state["gameDir"] = str(game)
        update()
        plugin.unlink()
        probe(bridge,False)
        plugin.write_bytes(resources["arm"])
        core.write_bytes(b"TifaEN.voice native AWC ID V5 TIFAID05")
        probe(bridge,False)
        core.write_bytes(data)
        core.rename(mod/"saved.exe")
        probe(launcher,False)
        (mod/"saved.exe").rename(core)
        record.write_text("{}",encoding="utf8")
        probe(bridge,False)
        update()
        config.write_text("{invalid",encoding="utf8")
        probe(launcher,False)
        update()
        probe(launcher)
        print("PASS",count,"read-only profile checks",hashlib.sha256(package).hexdigest())

if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("tools", type=Path)
    cli.add_argument("exe", type=Path)
    cli.add_argument("setup", type=Path, nargs="+")
    args = cli.parse_args()
    sys.path.insert(0,str(args.tools.resolve()))
    from check_setup import get_resources
    for path in args.setup:
        run(args.exe.resolve(),path.resolve(),get_resources)

