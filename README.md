# GTA6 蒂法英文语音包

这个非官方 AI 语音包把露西亚的英文对白换成蒂法音色。需要先安装 [VODKA 版蒂法角色 Mod](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/latest)。英文配音和字幕语言可以分别设置。

## 1.0.1 剧情语音更新

已装 1.0.0 的用户只需[下载剧情语音补丁](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.1/GTA6-Tifa-Voice-Story-Update.zip)（751.6 MB）。首次安装请先按下方步骤装好 1.0.0。

这次补入了旧清单缺少的过场和任务对白，共 1,271 条音轨。这里的音轨按声道计数，一场戏可能占多条。补丁保留原有 35,693 条音轨和原解码器。游戏播放时无需运行 AI 模型。

1. 退出游戏和启动器，语音包所在磁盘预留 5 GB 空间。
2. 完整解压补丁，确保 `TifaStoryUpdate.exe` 与 `StoryFix.bin` 在一起。
3. 运行 `TifaStoryUpdate.exe`，选择平时使用的 `vodka-launcher.exe`、`TifaBridge.exe` 或已安装的 `TifaMod/TifaEN.voice`，核对路径并确认。
4. 等待校验完成，从原启动器进入游戏。更新器只替换语音文件。已安装补丁时会提示当前版本。

## 首次安装底包

[1.0.0 完整版](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/tag/v1.0.0)有两个 ZIP，合计约 2.98 GB。

| 文件 | 内含 |
| --- | --- |
| [下载 Part 1](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.0/GTA6-Tifa-Voice-Part1.zip) · 1.50 GB | 安装程序、中文说明、第一段语音 |
| [下载 Part 2](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.0/GTA6-Tifa-Voice-Part2.zip) · 1.48 GB | 第二段语音 |

1. 底包支持 Windows x64 的 VODKA 0.8.1 和 0.9.0-rc.4 所用的[蒂法 2.1.6](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/tag/v2.1.6-pc)，也能识别带 V3 解码器的新版蒂法。LMB 和 LarpCity 暂不支持。
2. 下载后另留 6.2 GB 空间。将两个 ZIP 分别解压到同一个文件夹，确保 `TifaVoiceSetup.exe`、`TifaEN.voice.001`、`TifaEN.voice.002` 并排放置。
3. 退出游戏和启动器。运行 `TifaVoiceSetup.exe`，选择平时使用的 `vodka-launcher.exe` 或 `TifaBridge.exe`，确认安装。装完底包再运行上方的 1.0.1 补丁。

## 覆盖范围与排查

对两个剧情库的 233,768 条音轨做了离线筛查，使用原始音频包和实际语音解码器验证了新增索引。声纹匹配有误差，重叠、噪声大或特别短的台词仍可能保留原声或混入其他声音。离线回放无法保证每个游戏场景都走相同的播放路径。

请使用英文配音和默认的 libopus 解码器。强制设置 `LARP_OPUS=pure` 会跳过替换。启动器日志应显示 `[Tifa EN] ready, 36964 streams, 4339203 packet keys, lossless V3`。日志里的首次命中仅表示成功替换过一个音频包。

退出游戏后，将 `TifaMod/TifaEN.voice` 改名为 `TifaEN.off` 即可暂停，改回原名可恢复。彻底移除或升级角色 Mod 前，请按[安装包说明](Source/tifa/voice/VoicePack.txt)恢复原组件。

## English

[Download the 1.0.1 story update](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.1/GTA6-Tifa-Voice-Story-Update.zip) if you already have the 1.0.0 English voice add-on. It adds 1,271 previously missing tracks from cutscenes and scripted dialogue. Counts include separate channels of the same scene.

For a new installation, install [Tifa for VODKA](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/latest) on Windows x64, then download [Part 1](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.0/GTA6-Tifa-Voice-Part1.zip) and [Part 2](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.0/GTA6-Tifa-Voice-Part2.zip) of the base add-on. Extract both into one folder. Close the game and launcher. Run `TifaVoiceSetup.exe` and select your launcher or bridge.

To update, allow 5 GB of free space and extract the entire patch ZIP. Keep `StoryFix.bin` next to `TifaStoryUpdate.exe`. Run the updater and select your Tifa launcher, bridge or installed `TifaEN.voice`. It verifies both files and replaces only the bank. Use English dialogue and the default libopus decoder. Offline replay covered each added track. Overlapping voices, short lines and noisy scenes may still contain original speech.

## 项目说明

非官方 AI 换声作品，供个人非商业使用。英文音色使用 [MasterCorneo 的 Tifa 模型](https://huggingface.co/MasterCorneo/Corneo-Tifa-RVC)，底包音轨定位参考 [JoJohanse 的音轨表](https://github.com/JoJohanse/mandy-total-replace/tree/v2.0.0)。无损存储保留换声后生成的 48 kHz 单声道 PCM16 采样。语音和角色权利归各自权利人。

[代码与构建说明](BUILD.md) · [发布记录](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases)
