# Read just the local 2.1.6 release resources, independently of the installed wardrobe.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Setup,[Parameter(Mandatory)][string]$Dest)
$ErrorActionPreference='Stop'
$Package=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($Setup))
if ($Package.GetName().Version.ToString() -ne '2.1.6.0'){throw 'Expected the Tifa 2.1.6 VODKA setup.'}
$info=[ordered]@{}
foreach($key in 'inputs','arm','recovery','tool','bridge','core','stable'){
    $stream=$Package.GetManifestResourceStream($key)
    if(!$stream){throw "Missing $key resource"}
    if ($key -in @('core','stable')) {
        $stream=[IO.Compression.GZipStream]::new($stream,[IO.Compression.CompressionMode]::Decompress)
    }
    try{
        if($key -in @('bridge','core','stable')){
            $mem=[IO.MemoryStream]::new()
            $hash=[Security.Cryptography.SHA256]::Create()
            try{
                $stream.CopyTo($mem)
                $mem.Position=0
                $info[$key]=@([BitConverter]::ToString($hash.ComputeHash($mem)).Replace('-',''),$mem.Length)
            }finally{$hash.Dispose();$mem.Dispose()}
        }else{
            $leaf=@{inputs='inputs.txt';arm='tifa_native.dll';recovery='lucia-restore.dll';tool='viper-patch.exe'}[$key]
            $to=[IO.File]::Open((Join-Path $Dest $leaf),[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
            try{$stream.CopyTo($to)}finally{$to.Dispose()}
        }
    }finally{$stream.Dispose()}
}
[IO.File]::WriteAllText((Join-Path $Dest 'release.json'),($info|ConvertTo-Json))
