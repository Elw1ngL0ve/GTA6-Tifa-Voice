"""Package the already installed compact English bank. Never install or run the game."""
from pathlib import Path
import gzip, hashlib, json, os, shutil, subprocess, sys, zipfile
from tempfile import TemporaryDirectory

here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parents[1]))
from package_local import R, game, engine, csc, sha, pair, build

base=R/'out/tifa'
stage=R/'build/voice-en/voice-kit/published'
installer=R/'tifa/Installer'
bank=engine/'TifaEN.voice'
dest=base/'voice-en/GTA6-Tifa-English-Voice-VODKA.zip'
image=stage/'game_scarlett_master.tifa.viper'
core=stage/'vodka.exe'
stable=stage/'vodka-081.exe'

def prepare():
    # Use the release ZIP. The standalone setup may already be a newer local build.
    stage.mkdir(exist_ok=True,parents=True)
    setup=stage/'PublishedSetup.exe'
    with zipfile.ZipFile(base/'Tifa-Lockhart-Classic-2.1.6.zip') as archive:
        with archive.open('VODKA/GTA6-Tifa-VODKA-Setup.exe') as src, setup.open('xb') as dst:
            shutil.copyfileobj(src,dst)
    subprocess.run(['powershell.exe','-NoProfile','-File',here/'voice_release.ps1',
                    '-Setup',setup,'-Dest',stage],check=True)
    subprocess.run([stage/'viper-patch.exe',game/'game_scarlett_master.exe','--mod',
                    stage/'tifa_native.dll','--config',R/'config/tifa/tifa_native.toml','-o',image],check=True)
    # The stable host must use the baseline tree and its own shaders.
    with TemporaryDirectory(dir=stage,prefix='stable-') as temp:
        path=Path(temp)
        pair('tifa',image,stable_core=path/'core')
        if not build('tifa',stable_core=path/'core',product_dir=path,voice_addon=True):
            raise RuntimeError('Build failed for the 0.8.1 English add-on')
        (path/'vodka.exe').replace(stable)
    if '--reuse-rc' in sys.argv:
        with zipfile.ZipFile(dest) as archive:
            (stage/'previous.exe').write_bytes(archive.read('TifaVoiceSetup.exe'))
        subprocess.run(['powershell.exe','-NoProfile','-Command',
            "$ErrorActionPreference='Stop'; $app=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $pwd 'previous.exe'))); "
            "$s=[IO.Compression.GZipStream]::new($app.GetManifestResourceStream('host'),[IO.Compression.CompressionMode]::Decompress); "
            "$f=[IO.File]::Create((Join-Path $pwd 'vodka.exe'));try{$s.CopyTo($f)}finally{$f.Dispose();$s.Dispose()}"],cwd=stage,check=True)
    else:
        try:
            pair('tifa',image)
            if not build('tifa',product_dir=stage):
                raise RuntimeError('Build failed for the 2.1.6 English add-on')
        finally:
            pair('tifa',base/'game_scarlett_master.tifa.viper')

def bridge_for_release(meta):
    profile=(installer/'Profile.cs').read_text(encoding='utf-8-sig')
    start=profile.index('static Item Current(Item r)')
    for item,path in [('Module/tifa_native.dll',stage/'tifa_native.dll'),
                      ('Recovery/lucia-restore.dll',stage/'lucia-restore.dll'),('result',image)]:
        at=profile.index('{',profile.index('"'+item+'"',start))+1
        profile=profile[:at]+'r.hash="'+sha(path)+'";r.size='+str(path.stat().st_size)+';'+profile[profile.index('}',at):]
    (stage/'Profile.cs').write_text(profile,encoding='utf8')
    for label,(digest,size) in [('Core',(sha(core),core.stat().st_size)),('Stable',(sha(stable),stable.stat().st_size))]:
        (stage/(label+'Id.cs')).write_text('internal static partial class Setup { const string '
            +label+'Hash="'+digest+'"; const long '+label+'Size='+str(size)+'; }\n',encoding='utf8')
    others=[str(installer/f) for f in ['BridgeCommon.cs','Compatibility.cs','Language.cs','Bridge.cs']]
    return csc(stage,'TifaBridge',['CoreId.cs','StableId.cs','Profile.cs',*others],dict(inputs=stage/'inputs.txt'))

def package():
    meta=json.loads((stage/'release.json').read_text(encoding='utf-8-sig'))
    bridge=bridge_for_release(meta)
    compressed={}
    for key,p in [('host',core),('stable',stable),('bridge',bridge)]:
        target=stage/(key+'.gz')
        target.write_bytes(gzip.compress(p.read_bytes(),compresslevel=7,mtime=0))
        compressed[key]=target
    dest.parent.mkdir(parents=True,exist_ok=True)
    downloads=stage/'downloads'
    downloads.mkdir(exist_ok=True)
    part=stage/'bundle.part'
    with (bank.open('rb') as source, zipfile.ZipFile(part,'w',allowZip64=True) as pack,
          zipfile.ZipFile(downloads/'GTA6-Tifa-Voice-Part1.zip','w') as first,
          zipfile.ZipFile(downloads/'GTA6-Tifa-Voice-Part2.zip','w') as second):
        header=source.read(64)
        size=os.fstat(source.fileno()).st_size
        if header[:8]!=b'TIFAVC03' or int.from_bytes(header[48:56],'little')+4*65537+16*int.from_bytes(header[24:32],'little')!=size:
            raise ValueError('A complete compact voice bank is required.')
        fingerprint=hashlib.sha256()
        # Two independently extractable archives for Releases, one ordinary ZIP locally.
        cut=size//2
        lines=int.from_bytes(header[32:40],'little')
        if size-cut>1_950_000_000:
            raise ValueError('Bank exceeds the two-part release layout')
        with pack.open('TifaEN.voice','w',force_zip64=True) as output:
            for name,z,left in [('001',first,cut),('002',second,size-cut)]:
                with z.open('TifaEN.voice.'+name,'w') as split:
                    while left:
                        buf=header or source.read(min(4194304,left))
                        header=b''
                        if not buf:
                            raise EOFError('Truncated bank')
                        left-=len(buf)
                        output.write(buf)
                        split.write(buf)
                        fingerprint.update(buf)
        values={'Hash':fingerprint.hexdigest().upper(),'BaseCore':meta['core'][0],
                'BaseStable':meta['stable'][0],'NewStable':sha(stable),
                'BaseBridge':meta['bridge'][0],'NewCore':sha(core),'NewBridge':sha(bridge)}
        (stage/'Payload.cs').write_text('internal static class Payload {\n'
            +'internal const long Bytes='+str(size)+'L;\n'
            +''.join('internal const string '+k+'="'+v+'";\n' for k,v in values.items())+'}\n',encoding='utf8')
        exe=csc(stage,'TifaVoiceSetup',[str(here/'VoiceSetup.cs'),'Payload.cs'],compressed,True)
        for z in (pack,first):
            z.write(exe,exe.name,compress_type=zipfile.ZIP_DEFLATED)
            z.writestr('README.txt',(here/'VoicePack.txt').read_text(encoding='utf-8-sig').replace('\n','\r\n').encode('utf-8-sig'),
                       compress_type=zipfile.ZIP_DEFLATED)
    final_size=part.stat().st_size
    part.replace(dest)
    print('ZIP',dest,final_size,'voice',size,'lines',lines,'parts',first.filename,second.filename,flush=True)

if __name__=='__main__':
    if '--prepared' not in sys.argv: prepare()
    package()
