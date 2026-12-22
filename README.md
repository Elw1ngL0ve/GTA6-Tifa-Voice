# GTA6 蒂法英文语音 1.0.2

已安装 [VODKA 版蒂法 Mod](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/latest) 的玩家，请按当前**语音包版本**选择下载。解压后运行 **`TifaVoice102.exe`**，无需独立下载器。

| 当前安装情况 | 需要下载的文件 |
| --- | --- |
| 已有英文语音 1.0.0 或 1.0.1 | 只需[累积补丁](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/GTA6-Tifa-Voice-Update-1.0.2.zip) · 706.94 MB |
| 首次安装英文语音 | [完整包 Part 1](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/GTA6-Tifa-Voice-1.0.2-Part1.zip) · 1.74 GB 和 [Part 2](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/GTA6-Tifa-Voice-1.0.2-Part2.zip) · 1.72 GB，两个都要下载 |

完整包和累积补丁二选一。1.0.2 已包含剧情更新，无需再装 1.0.1。

### 安装和更新

支持 Windows x64 上的蒂法 Mod 2.1.6 至 2.1.9 及配套的 VODKA 0.8.1、0.9.0-rc.4 和 0.9.0。暂不支持 LMB 和 LarpCity。

1. 关闭游戏和启动器。解压后，安装盘另留 4 GB 空间。若曾把语音改名为 `TifaEN.off`，先改回 `TifaEN.voice`。
2. 解压到游戏目录以外的新文件夹。更新时将 `Tracks.bin` 与 `TifaVoice102.exe` 放在一起。首次安装时将两个 ZIP 解压到同一文件夹，确保 `TifaEN.voice.001`、`TifaEN.voice.002` 和 `TifaVoice102.exe` 在一起。
3. 运行 `TifaVoice102.exe`，选择平时使用的 `vodka-launcher.exe`、`TifaBridge.exe` 或已安装的 `TifaMod/TifaEN.voice`，核对路径并确认。安装器会自动合并、校验语音并更新配套播放器和桥接程序。
4. 等待完成提示后从原启动器进入游戏，使用英文配音和默认 libopus 解码器。字幕语言可以单独设置。

## 1.0.2 更新内容

- 露西亚的独立对白按音轨 ID、音频库和原始位置替换。收录 39,048 条独立音轨，另有 39,243 条杰森独立音轨受到保护。
- 补入部分双人行动和支线任务对白。347 个多人混音场景只在制作时识别说话人，同一句对白的多个声道使用同一份转换录音，以减少重音和叠声。
- 新版无损压缩保留 48 kHz 音频的全部采样。安装后的语音文件为 3,435,236,467 字节，比 1.0.1 小约 215 MB。游戏运行时无需加载 AI 模型。

**已知限制**　离线回放和 4,403,352 个音频块的无损比对已完成。尚未在游戏中逐场试听。多人抢话、背景噪声和很短的台词仍可能漏替换，或让其他角色短暂出现蒂法的音色。

## English · Tifa Mod voice add-on

Use **`TifaVoice102.exe`** with [Tifa for VODKA](https://github.com/Elw1ngL0ve/GTA6-Tifa/releases/latest) 2.1.6–2.1.9. For voice 1.0.0 or 1.0.1, extract only the [cumulative patch](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/GTA6-Tifa-Voice-Update-1.0.2.zip). If this is your first voice installation, extract [Part 1](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/GTA6-Tifa-Voice-1.0.2-Part1.zip) and [Part 2](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/GTA6-Tifa-Voice-1.0.2-Part2.zip) into the same folder. Run `TifaVoice102.exe` and select your Tifa launcher. Close the game and launcher before installation and allow 4 GB of free space after extraction. Use English dialogue and the default libopus decoder.

Isolated dialogue uses track IDs. Only mixed scenes use offline speaker recognition. Overlapping voices, noise or very short lines can leave original speech or briefly change another character’s voice. Offline checks are complete. In-game listening is still pending.

## 蒂法角色版停用与恢复

使用角色版时，退出游戏，将 `TifaMod/TifaEN.voice` 改名为 `TifaEN.off` 即可停用，恢复原名后重新启动即可启用。强制设置 `LARP_OPUS=pure` 会跳过语音替换。

要恢复此前的角色版播放器，请先停用语音，关闭游戏和启动器。将 `TifaMod/vodka.exe.before-EN102` 与上一级目录的 `TifaBridge.exe.before-EN102` 成对恢复为原文件名。如有 `TifaEN.install.json.before-EN102`，也请同时恢复。若从 1.0.0 升级，保留原来的 `.before-TifaEN` 文件，彻底恢复时再按[底包说明](Source/tifa/voice/VoicePack.txt)操作。

<details>
<summary>可选 · 未安装蒂法 Mod，只想更换语音 / Optional voice-only download</summary>

[下载独立语音工具 TifaVoiceDownloader.exe · 25.18 MB](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/TifaVoiceDownloader.exe)

**只换露西亚的英文声音，保留原角色外观。无需安装蒂法角色 Mod。** 使用 Windows x64 和原版 VODKA 0.8.1、0.9.0-rc.4 或 0.9.0。暂不支持 LMB 和 LarpCity。

1. 首次使用 VODKA 时，先配置好游戏和原版 `vodka.exe`，然后退出游戏和启动器。
2. 运行 `TifaVoiceDownloader.exe`，选择原版 `vodka-launcher.exe`，点击 **下载并启用英文语音**。首次下载约 3.46 GB，安装盘请预留 7.1 GB。可以暂停后续传。
3. 下载器会自动校验、合并语音文件，添加独立播放器 `vodka-voice.exe`，并切换所选启动器的播放器路径。原来的 `vodka.exe`、游戏文件、模型和存档都会保留。
4. 完成后用原启动器进入游戏，使用英文配音和默认 libopus 解码器。字幕可独立选择。想听回原声时，在下载器里选择同一个启动器，点击 **切回原声**。已下载的语音会保留。

**离线安装**　有完整包 [Part 1](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/GTA6-Tifa-Voice-1.0.2-Part1.zip) 和 [Part 2](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/GTA6-Tifa-Voice-1.0.2-Part2.zip) 时，将两个 ZIP 原样放在独立下载器旁，保留原文件名，无需解压。下载器会直接读取本地文件。

**[Download TifaVoiceDownloader.exe](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/TifaVoiceDownloader.exe)** to change Lucia’s English voice while keeping her original appearance. No Tifa character mod is required. Use a standard Windows x64 VODKA 0.8.1, 0.9.0-rc.4 or 0.9.0 launcher configured to use the original `vodka.exe`.

Close the game and launcher, run the downloader, select `vodka-launcher.exe` and click **Download and enable**. Allow 7.1 GB of free space for a 3.46 GB download and installation. Downloads can resume. For offline use, place both complete ZIPs beside the downloader without extracting or renaming them. Setup adds a separate voice player and updates the launcher’s player path. Start the game as usual with English dialogue and the default libopus decoder. Choose **Restore original** in the downloader to switch back and keep the downloaded bank.

</details>

## 项目说明

非官方 AI 换声作品，供个人非商业使用。英文音色使用 [MasterCorneo 的 Tifa 模型](https://huggingface.co/MasterCorneo/Corneo-Tifa-RVC)，底包音轨定位参考 [JoJohanse 的音轨表](https://github.com/JoJohanse/mandy-total-replace/tree/v2.0.0)。角色与对白关联参考 [SixNG](https://github.com/holdmysocks/SixNG#dialogue-links)。语音和角色权利归各自权利人。

[代码与构建说明](BUILD.md) · [发布记录](https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases)
