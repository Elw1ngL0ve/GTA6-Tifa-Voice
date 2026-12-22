# Building the Tifa English voice add-on

The files in Source contain the VODKA voice decoder, installer and build changes. They apply to the [Tifa 2.1.6 sources](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/download/v2.1.6-pc/GTA6-Tifa-Source.zip). The baseline VODKA source and third-party notices are in VODKA-Source.zip inside that archive.

1. Extract VODKA-Source.zip. Merge this repository's Source folder into the extracted Source directory. Follow the base project's instructions to prepare the toolchain and paired RC image.
2. Set GTA_GAME to your local game directory and GTA_ENGINE to the TifaMod directory containing TifaEN.voice. Use a TIFAVC03 voice bank. The release installer joins TifaEN.voice.001 and TifaEN.voice.002 in numeric order to produce this file.
3. Put the [2.1.6 VODKA installer](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/download/v2.1.6-pc/GTA6-Tifa-VODKA-Setup.exe) in a ZIP as VODKA/GTA6-Tifa-VODKA-Setup.exe. Save that ZIP as out/tifa/Tifa-Lockhart-Classic-2.1.6.zip. Keep the base build's out/tifa/game_scarlett_master.tifa.viper image available.
4. From the merged Source directory on Windows, run python -B tifa/voice/bundle_voice.py with Python 3.12, Windows PowerShell and the base toolchain. The script builds the stable and RC hosts, produces the matching bridge, then writes the local ZIP to out/tifa/voice-en and the two release parts to build/voice-en/voice-kit/published/downloads.

The voice model and original game files are not included. The program code follows the base project's GPL terms. See COPYING and the notices in the original source archive. Audio and third-party assets retain their respective rights.
