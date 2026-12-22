# GTA6 蒂法英文语音包

为 [蒂法角色 Mod 2.1.6](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/tag/v2.1.6-pc) 提供英文配音。使用 AI 转换露西亚的英文台词，保留原对白时间。包含 35,693 条英语音轨，采用 48 kHz 单声道 PCM16 无损存储。

## 下载

**两个 ZIP 都要下载**，合计约 2.98 GB。Windows 自带的解压功能即可使用。

| 文件 | 内含 |
| --- | --- |
| [下载 Part 1](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.0/GTA6-Tifa-Voice-Part1.zip) · 1.50 GB | 安装程序、中文说明、第一段语音 |
| [下载 Part 2](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.0/GTA6-Tifa-Voice-Part2.zip) · 1.48 GB | 第二段语音 |

适用 Windows 64 位、VODKA **0.8.1 稳定版**和 **0.9.0-rc.4**。请先安装对应的 [VODKA 版蒂法角色 Mod](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/download/v2.1.6-pc/GTA6-Tifa-VODKA-Setup.exe)。LMB 和 LarpCity 暂不支持。

## 安装

1. 下载后另留 6.2 GB 空间。将两个 ZIP 分别解压到**同一个文件夹**。确认 `TifaVoiceSetup.exe`、`TifaEN.voice.001`、`TifaEN.voice.002` 三个文件并排放置。
2. 退出游戏和启动器。双击 `TifaVoiceSetup.exe`，选择平时使用的 `vodka-launcher.exe`，也可选择对应的 `TifaBridge.exe`。
3. 确认目录。安装程序自动识别版本、合并语音并校验内容。安装完成后，从原启动器进入游戏，选择英文配音。字幕语言可以单独设置。

安装程序保留原有角色模型、服装、存档和启动器配置。使用默认的 libopus 音频解码器，强制使用 `LARP_OPUS=pure` 时会跳过语音替换。部分多人对白仍可能混有原声，未匹配的片段继续播放原声。

## 暂停或移除

退出游戏后，将 `TifaMod/TifaEN.voice` 改名为 `TifaEN.off` 即可暂停，改回原名可恢复。彻底移除或升级角色 Mod 前，请按 [安装包说明](Source/tifa/voice/VoicePack.txt) 恢复原组件。

## English

This unofficial AI voice conversion add-on replaces Lucia's English dialogue with a Tifa voice. Install the VODKA edition of Tifa 2.1.6 first. Supported hosts are VODKA 0.8.1 and 0.9.0-rc.4 on Windows x64.

Download **both** ZIP files above and extract them into the same folder. Exit the game and launcher, then run `TifaVoiceSetup.exe` and select `vodka-launcher.exe` or `TifaBridge.exe`. The installer combines both audio parts and selects the matching decoder. Start the game from your usual launcher with English dialogue enabled. Some mixed-speaker scenes may retain original voices.

## 项目说明

非官方 AI 换声作品，供个人非商业使用。英文音色使用 [MasterCorneo 的 Tifa 模型](https://huggingface.co/MasterCorneo/Corneo-Tifa-RVC)，音轨定位参考 [JoJohanse 的音轨表](https://github.com/JoJohanse/mandy-total-replace/tree/v2.0.0)。无损指保留转换后的全部 PCM 采样。语音和角色权利归各自权利人。

[代码与构建说明](BUILD.md) · [发布记录](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases)
