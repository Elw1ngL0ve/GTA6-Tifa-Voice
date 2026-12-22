import os,sys,subprocess,shutil,pathlib
P=pathlib.Path
R=P(__file__).resolve().parent
os.chdir(R)
(R/'build').mkdir(exist_ok=True)
rust=P(os.getenv('GTA_RUST',R/'toolchain/rust-gnu'))
gnu='x86_64-pc-windows-gnu'
ms='x86_64-pc-windows-msvc'
tools=P(os.getenv('GTA_TOOLS',R/'toolchain'))
llvm=next(tools.glob('llvm-mingw-*'))/'bin'
std=next(tools.glob('rust-std-*'))/('rust-std-'+ms)
for lib in ('libgcc.a','libgcc_eh.a'):
 dst=llvm.parent/'x86_64-w64-mingw32/lib'/lib
 if not dst.exists():shutil.copy2(rust/'lib/rustlib'/gnu/'lib/self-contained'/lib,dst)
env=os.environ.copy()
env.update(PATH=os.pathsep.join(map(str,[rust/'bin',llvm,rust/'lib/rustlib'/gnu/'bin',rust/'lib/rustlib'/gnu/'bin/self-contained',env['PATH']])),CARGO_HOME=os.getenv('GTA_CARGO_HOME',str(R/'.cargo-home')),CARGO_INCREMENTAL='0',CARGO_BUILD_JOBS='8',CARGO_PROFILE_RELEASE_DEBUG='0')
def runtime_shaders(stable=False):
 # Both editions use the same paths. Only the differing file identities
 # need a second row. Keep the original stable files shared with 2B.
 import hashlib
 root=P(os.environ['GTA_VODKA_SHADERS'])
 overrides={}
 if stable:
  for line in (R/'tifa/Installer/stable-shaders.txt').read_text('utf8').splitlines():
   _,key,_,digest,size,_=line.split('|')
   overrides[key]=digest,size
 for line in (R/'tifa/Installer/inputs.txt').read_text('utf-8-sig').splitlines():
  kind,key,_,digest,size,_=line.split('|')
  if kind!='runner' or not key.startswith('shader-replace/'):continue
  rel=P(key).relative_to('shader-replace')
  file=root/rel
  if stable:
   digest,size=overrides.pop(key,(digest,size))
   file=R/'tifa'/key
   if not file.is_file():file=R/key
  if not file.is_file() or file.stat().st_size!=int(size) or hashlib.sha256(file.read_bytes()).hexdigest().upper()!=digest:
   raise RuntimeError(f'Expected VODKA {"0.8.1" if stable else "0.9.0-rc.4"} shader at {file}')
  yield rel,file
 if overrides:raise RuntimeError('Unmatched stable shaders: '+str(list(overrides)))

def build(name,*,stable_core=None,product_dir=None,voice_addon=False):
 stable=stable_core is not None
 if stable and name!='tifa':raise ValueError(name)
 e=env.copy()
 e.pop("TIFA_VOICE_EN",None)
 if name=='tifa' and (not stable or voice_addon):e['TIFA_VOICE_EN']='1'
 if name in ('tifa','tifa-plugin'):
  from tifa.guides348 import generate
  generate()
  e.update(TIFA_GUIDE348=str(R/'build/guide348.bin'),TIFA_MAP348=str(R/'build/map348.bin'))
 plug=name.endswith('-plugin')
 if name=='tifa':e['TIFA_INVISIBLE368']='1'
 targets={'optimized':('optimized','QTE2-SMOOTH1217-DRIVE'),'tifa':('tifa/core','TIFA-2.1.6'),'twob':('twob/core','2B-V36')}
 args=[]
 if plug:
  cwd=name.split('-')[0]+'/client/plugin'
  e.update(CARGO_TARGET_DIR=str(R/'build'/name),CARGO_ENCODED_RUSTFLAGS='\x1f'.join(['--sysroot',str(std),'-C','link-arg=/NOENTRY','-C','link-arg=/NODEFAULTLIB','-C','link-arg=/DYNAMICBASE','-C','link-arg=/Brepro','-C','linker=rust-lld.exe','--remap-path-prefix='+str(R)+'=source','--remap-path-prefix='+str(R/name.split('-')[0])+r'=source\launcher070\rpf289\native291'+'\\'+('tifa330' if name=='tifa-plugin' else 'twob32'),'--remap-path-prefix='+str(P.home())+'=user']))
  filename='tifa_native.dll'
 else:
  flags='-C link-self-contained=yes -C link-arg=-static -C link-arg=-lunwind -C link-arg=-Wl,--no-insert-timestamp'
  if name in targets:
   cwd,tag=targets[name]
   cwd=stable_core if stable else optimized_tree() if name=='optimized' else 'build/paired/'+cwd
   if name in ('tifa','twob'):e['TIFA_HAIR_CAPTURE_BUILD']='1'
   e['VODKA_BUILD_ID']=('da4549a76632-' if name=='twob' or stable else '2c103816123d-')+tag
   args=['-p','larp'];flags='-C target-cpu=x86-64-v3 '+flags
   if stable:flags+=' --cfg tifa_vodka_081'
   filename='vodka.exe'
   p=P(cwd)/'target/shader-replace'
   if name=='twob':
    shutil.copytree('shader-replace',p,dirs_exist_ok=True)
    shutil.copytree("tifa/shader-replace",p,dirs_exist_ok=True)
   else:
    for rel,file in runtime_shaders(stable):
     (p/rel).parent.mkdir(parents=True,exist_ok=True)
     shutil.copy2(file,p/rel)
   for s in p.rglob('*'):
    if s.is_file():s.touch()
  elif name=='tool':
   cwd='VIper';args=['-p','viper-patch'];filename='viper-patch.exe'
  else:
   cwd='build/paired/'+name.split('-')[0]+'/Restore';filename='protagonist_swap.dll'
  e.update(CC='x86_64-w64-mingw32-clang',CXX='x86_64-w64-mingw32-clang++',AR='x86_64-w64-mingw32-ar',CXXSTDLIB='c++',CARGO_TARGET_X86_64_PC_WINDOWS_GNU_LINKER='x86_64-w64-mingw32-clang',CARGO_PROFILE_RELEASE_LTO='off',CARGO_PROFILE_RELEASE_STRIP='symbols',CARGO_PROFILE_RELEASE_CODEGEN_UNITS='12',CARGO_PROFILE_RELEASE_OPT_LEVEL='2',CARGO_TARGET_DIR=str(R/('build/runtime-'+name if name in targets else 'build/tools-'+name)),RUSTFLAGS=flags)
 target=ms if plug else gnu
 label='tifa-stable' if stable else name
 print('Building',label,flush=True)
 with open(R/'build'/(label+'.log'),'w') as f:
  p=subprocess.run([rust/'bin/cargo.exe','build','--locked','--release','--target',target,*args],cwd=cwd,env=e,stdout=f,stderr=subprocess.STDOUT)
 if p.returncode:print('FAILED',label,flush=True);return False
 dest=product_dir if product_dir is not None else (stable_core.parent if stable else R/'out'/name)
 dest.mkdir(exist_ok=True,parents=True)
 shutil.copy2(P(e['CARGO_TARGET_DIR'])/target/'release'/filename,dest/filename)
 print('OK',label,flush=True);return True
if __name__=='__main__':
 if not sys.argv[1:]:sys.exit('See BUILD.md')
 sys.exit(int(not all(build(x) for x in sys.argv[1:])))
