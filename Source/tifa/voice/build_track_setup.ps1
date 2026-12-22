# SPDX-License-Identifier: GPL-3.0-or-later
# Reuse the paired player resources from a local 1.0.2 package.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PlayerPackage,
    [Parameter(Mandatory)][string]$Destination,
    [string]$Payload=(Join-Path $PSScriptRoot 'TrackPayload.cs'),
    [switch]$SplitBank
)
$ErrorActionPreference='Stop'
$destinationDir=(Resolve-Path -LiteralPath $Destination).Path
$setup=Join-Path $destinationDir 'TifaVoice102.exe'
if (Test-Path -LiteralPath $setup) {throw 'Use an empty output directory.'}
$app=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $PlayerPackage).Path))
$cc=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$flags=@('/nologo','/target:winexe','/optimize+','/platform:x64','/codepage:65001',"/out:$setup",
         '/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll')
if($SplitBank) {$flags+='/define:SPLIT_BANK'}
foreach($name in $app.GetManifestResourceNames()){
    if($name -notmatch '^((host|stable|bridge)21[6789]|trial\.map)$'){throw 'Unexpected component name'}
    $path=Join-Path $destinationDir $name
    $stream=$app.GetManifestResourceStream($name)
    $f=[IO.File]::Open($path,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
    try{$stream.CopyTo($f)}finally{$f.Dispose();$stream.Dispose()}
    $flags+="/resource:$path,$name"
}
& $cc @flags (Join-Path $PSScriptRoot 'TrackUpdate.cs') $Payload
if($LASTEXITCODE -ne 0){throw 'Track setup compilation failed.'}
