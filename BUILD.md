# Building the Tifa English voice add-on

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
