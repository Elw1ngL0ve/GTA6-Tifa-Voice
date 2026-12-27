# Building the Tifa English voice add-on

## Voice downloader 1.0.3.0

The program uses the existing 1.0.2 audio endpoints. Character mode checks the current launcher configuration, installation ownership and ID05 markers inside the x64 player. Standalone mode still verifies original VODKA binaries. The read-only command `TifaVoiceDownloader.exe --probe "C:\VODKA\vodka-launcher.exe"` emits UTF-8 JSON to redirected stdout. Exit codes are 0 for compatible, 1 for rejected and 2 for bad arguments. A bank label denotes its header only. Actual reuse requires the full SHA-256 digest.

To exercise trusted local releases offline, run `python -B VerifyVoice.py <VODKA-source-tools-folder> <downloader.exe> <setup.exe> [more-setups...]`. It requires Python 3.10+ and the tools folder from the 2.1.18 character sources. Test inputs stay in a temporary folder.

The existing signed feed is independent of the audio and downloader assets. Only publish a new feed signed by the original release signer after verifying that the corresponding EXE is available. A signature for an older release cannot be reused.


The v090 resource now uses VODKA 0.9.2 (330ec3044bb2). The v081 resource remains on 0.8.1.

The standalone and character installations share the audio bank. Only the standalone player targets the original game image. It runs next to the original VODKA player, reusing the launcher’s game path, data, shaders and bindings. The downloader switches the `larpExe` field in the current launcher configuration and restores it on request.

The released downloader embeds two compressed players. To rebuild its interface with those same players, start Windows PowerShell from `Source/tifa/voice`, set `$original` to your local copy of `TifaVoiceDownloader.exe`, and use an empty output directory.

```powershell
$package = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($original))
$out = New-Item -ItemType Directory -Path (Join-Path $PWD 'standalone-build') -ErrorAction Stop
$compiler = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$options = @('/nologo','/codepage:65001','/optimize+','/platform:x64','/target:winexe',
    '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll',
    '/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll',
    ('/out:' + (Join-Path $out.FullName 'TifaVoiceDownloader.exe')))
foreach ($name in @('v081','v090')) {
    $p = Join-Path $out.FullName ($name + '.gz')
    $src = $package.GetManifestResourceStream($name)
    $dst = [IO.File]::Open($p,[IO.FileMode]::CreateNew)
    try { $src.CopyTo($dst) } finally { $src.Dispose()
        $dst.Dispose() }
    $options += "/resource:$p,$name"
}
& $compiler @options VoiceDownloader.cs VoiceBuild.cs
```

For your own VODKA player build, use the native-track changes below with the corresponding unmodified VODKA game profile for each branch. Enable `TIFA_VOICE_EN=1` and omit all character-specific build flags. Use the original executable identity, without the character image or its plugin. Update the uncompressed SHA-256 values in `VoiceBuild.cs` for your own binaries and embed them as gzip resources named `v081` and `v090`. The downloader reads only the numbered audio entries from the release ZIPs. It never executes the character installer inside Part 1.


## Native tracks and cumulative update 1.0.2

### Voice player

Use the [Tifa VODKA source package](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/download/v2.1.8-pc/GTA6-Tifa-Source.zip) for the character version you target. The 2.1.8 build uses the same character image as 2.1.7. The 2.1.6 image is different. Keep the character's own build scripts, third-party notices and local game inputs.

1. Merge `Source/tifa/core/crates/larp-opus/src` and `Source/tifa/voice` into the corresponding directories under the extracted VODKA source root. The top-level `Source/build.py` in this repository is for the original 2.1.6 package.
2. Run `python -B tifa/voice/setup_tracks.py` from that root. The storage callback records the file position of uncompressed reads and clears stale positions when buffers are reused. The player resolves the native track and the frame before applying the replacement.
3. Follow the base build’s Windows x64 instructions for the paired image, core and bridge. Build both the storage and Opus crates with `TIFA_VOICE_EN=1`, including the stable build if targeting VODKA 0.8.1. Generate the bridge for the same image and the SHA-256 of the player you built. A locally changed player will have its own digest.
4. Use the default libopus decoder and the installed `TifaEN.voice` beside the Tifa player. The ID05 directory expands once on load. The player also accepts earlier banks.

### Rebuilding the Windows updater

Use a local copy of `TifaVoice102.exe` from the release for the matching compressed player, bridge and trial copy-list resources. The setup program is compiled from `TrackUpdate.cs` and `TrackPayload.cs`. From `Source/tifa/voice` in Windows PowerShell, set `$original` to the path of the original executable and `$out` to an empty working folder. Run

```powershell
.\build_track_setup.ps1 -PlayerPackage $original -Destination $out -SplitBank
```

Use `-SplitBank` for the two public full-package parts. Omit the switch for the cumulative update or a single full bank. Distribute only the rebuilt executable alongside the appropriate data. The other files in the output directory are compiler inputs.

### Audio and patch format

`compact/shrink.rs` reads a locally prepared ID04 bank and the stored 1.0.0 audio. It compares all 960 samples of each encoded block, deduplicates identical blocks and writes the ID05 bank and `Tracks.bin`. The delta references only the common audio prefix of 1.0.0 and 1.0.1. `compact/recipe.rs` generates a second copy list for the original local trial. The public patch already contains all needed data. The paired components are checked before replacement and the installed result is checked against a single bank digest.

The voice model, private recordings and game archives are excluded. See [COPYING](COPYING) for the code license.

## Original package 1.0.0


The files in Source contain the VODKA voice decoder, installer and build changes. They apply to the [Tifa 2.1.6 sources](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/download/v2.1.6-pc/GTA6-Tifa-Source.zip). The baseline VODKA source and third-party notices are in VODKA-Source.zip inside that archive.

1. Extract VODKA-Source.zip. Merge this repository's Source folder into the extracted Source directory. Follow the base project's instructions to prepare the toolchain and paired RC image.
2. Set GTA_GAME to your local game directory and GTA_ENGINE to the TifaMod directory containing TifaEN.voice. Use a TIFAVC03 voice bank. The release installer joins TifaEN.voice.001 and TifaEN.voice.002 in numeric order to produce this file.
3. Put the [2.1.6 VODKA installer](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/download/v2.1.6-pc/GTA6-Tifa-VODKA-Setup.exe) in a ZIP as VODKA/GTA6-Tifa-VODKA-Setup.exe. Save that ZIP as out/tifa/Tifa-Lockhart-Classic-2.1.6.zip. Keep the base build's out/tifa/game_scarlett_master.tifa.viper image available.
4. From the merged Source directory on Windows, run python -B tifa/voice/bundle_voice.py with Python 3.12, Windows PowerShell and the base toolchain. The script builds the stable and RC hosts, produces the matching bridge, then writes the local ZIP to out/tifa/voice-en and the two release parts to build/voice-en/voice-kit/published/downloads.

The voice model and original game files are not included. The program code follows the base project's GPL terms. See COPYING and the notices in the original source archive. Audio and third-party assets retain their respective rights.


## Story update 1.0.1

The updater is independent of the launcher build. It copies the immutable base audio between the new bank header and the appended update data. It checks the original 1.0.0 bank and the combined SHA-256 before replacing the installed file.

To rebuild the updater in a Windows x64 .NET Framework developer prompt, go to Source/tifa/voice and run

```text
csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /out:TifaStoryUpdate.exe StoryUpdate.cs StoryPayload.cs
```

Place StoryFix.bin from the 1.0.1 release next to the executable. The two checksums in StoryPayload.cs identify this exact revision.

The compact/ directory contains the offline Rust encoder, index merger and packet replay harness for auditing the data format. These tools take locally prepared audio and game packet IDs. The speaker model, raw game recordings, conversion cache and game archives are excluded. The update retains the V3 loader in the base release.

### Signed-feed regression

Compile VerifyUpdate.cs with .NET Framework csc /platform:x64 /r:System.Web.Extensions.dll. Pass the trusted 1.0.2.5 EXE, the newly built EXE and the original signed 1.0.2.5 feed as three arguments. The test loads local binaries for reflection and uses a temporary mock profile. It verifies the existing feed, rejects altered or incomplete manifests and rejects an executable that does not match the signed entry. No installation or update is performed.
