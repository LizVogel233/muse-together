# Muse Together user guide

[Back to overview](../README.en.md) · [简体中文](guide.md) · [Download the portable build](https://github.com/LizVogel233/muse-together/releases/latest)

## Music, video and other audio

**What can the app pick up?** It analyzes the mix on your default Windows output device. A browser interview, game music and notifications from other apps can all appear in the same analysis or transcript. Audio playing only on a phone or TV stays there. If the spectrum stops updating after you change headphones or speakers, toggle **Analyze audio** off and on.

**Why can I hear audio but see no cover?** Titles, artwork, progress and controls depend on what the player or website exposes through [Windows media sessions](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager). Follow playback automatically or select one session. Drag and release to seek, or press `Esc` to cancel. Live streams and players without seeking show progress only.

**Try it locally first.** Enable **Analyze audio** and select **Spectrum**. The last 12 seconds run from left to right, with low frequencies at the bottom and high ones at the top. Brighter colors mean more energy. The chart cannot identify lyrics, instruments or a singer’s pitch. To try it without a scheduled task, select **Copy summary** and paste the text into your Muse chat.

## Transcribe voices

1. Select **Lyrics** during playback, even for dialogue in a video. The player can stay minimized. No lyrics page or lyric file is needed.
2. The app detects the language of each song by default. Backing tracks, multilingual vocals and overlapping speech can reduce accuracy. To choose a fixed language or another mode, stop transcription and open **Lyric settings**.
3. Turn on **Share with Muse** to include up to two excerpts from the last 30 seconds in the shared feed and **Copy summary**. Changing tracks, seeking well away from the current position or stopping transcription clears the excerpts.

| Mode | Audio window | How it works |
| --- | --- | --- |
| Light | 9 seconds | Runs Small on the CPU and requires AVX2 |
| Balanced | 16 seconds | Default mode, with Vulkan GPU acceleration when available |
| Immersive | 20 seconds | Emphasizes centered stereo vocals and retries with the original mix when needed |

Balanced and Immersive offer an optional [Large v3 Turbo](https://huggingface.co/ggerganov/whisper.cpp/blob/main/ggml-large-v3-turbo-q5_0.bin) download (about 574 MB), stored in `%LOCALAPPDATA%\MuseTogether\Models`. Both use Small without it. Transcription runs locally and downloading the model uploads no audio.

## First setup and upgrades

1. Exit the previous version, extract the full portable archive and keep the model and `runtimes` folder. The app is unsigned. Use the SHA-256 checksum on the release page to verify the download.
2. Select **Copy setup for Muse** or **Get started**. Confirming starts sharing and enables audio analysis, spectrum sharing, proactive messages and sharing on launch. Transcription is separate. When upgrading, select **Copy setup again**.
3. Paste the full instructions once into your existing desktop Muse chat. If prompted, grant read/write access only to `%USERPROFILE%\MuseTogether\Live`. Copy the instructions again if you change PCs or Windows accounts. Moving the app leaves the path unchanged.
4. Check that the ongoing Goal is linked to one Schedule. Verify its enabled state, interval and next run. Setup requests a check every 2 minutes and asks Muse to keep the Goal open during silence, inactivity or app shutdown. It asks to update an existing task in place. If there are multiple matches or linking is unsupported, check the actual settings first. Installing the app alone leaves existing tasks unchanged.

## Chat and personalize

- Press `Enter` to send. Drafts stay private. Each message can contain up to 600 characters, and up to 12 messages can await replies. A write confirmation means the message was saved to a local file. Muse can still reply when **Let Muse write first** is off.
- With **Share a memory from this song** on, a matching title and artist let the app include just your most recent earlier message for that song, up to 180 characters. This option is off by default.
- Select an avatar to use a photo or GIF. If you let Muse choose a name and avatar, Muse can update its local profile. Your Meta account profile stays unchanged.
- Choose Starry violet, Warm ivory, Fresh mint or Peach blush. Drag the divider to resize the layout or double-click to reset it. Press `F11` for full screen and `Esc` to exit.
- Choose interface and transcription languages separately. On first launch, the interface follows Windows and falls back to English for unsupported languages. Changing it updates the next setup text you copy and leaves earlier messages untouched.

![A sample conversation in the Warm ivory theme](cream.en.png)

<a id="recovery"></a>

## What if replies stop?

A receipt means the app received a local confirmation file. A reply is separate. Gray means sharing is off, yellow means waiting for the first receipt, green means one arrived in the last 7 minutes and orange means 7 minutes have passed without one. Hover for details.

1. Make sure the PC is awake, desktop sharing is on and Muse can read and write the shared folder.
2. Check the original task’s run history and `Enabled` switch in Muse. Frequent checks may be delayed or cancelled. A single `Cancelled` entry applies to that run alone and does not establish the cause.
3. If the task paused unexpectedly, re-enable it or choose **Resume** and send the instructions to your existing chat. Avoid duplicates. If cancellations recur, try a longer interval. Intervals above 7 minutes can trigger an orange light even when checks are working. The app cannot restart a Muse task automatically.

![Recovery prompt after 7 minutes without a receipt](recovery.en.png)

## Sharing and local data

- The app never opens your microphone or saves raw audio. The system mix may include calls and notifications. Turn off analysis and transcription before private calls. Muse may process shared text and images in the cloud.
- While sharing, `now.txt` updates about every 2 seconds. The task skips snapshots older than 15 seconds. You can control sharing of artwork (`cover.jpg`), spectrograms (`spectrum.png`) and transcript excerpts separately.
- Other local apps with permission can read or write shared files. The app cannot verify who wrote them. Stopping sharing normally clears the live summary, images and pending message files. A crash may leave files behind. Stopping cannot recall content Muse already read.
- **Pause for now** lasts until the next launch. **Auto-share on launch** restores your sharing choices and any previously enabled transcription. Manual sharing stops after 1 hour. To stop scheduled checks permanently, disable the task in Muse.
- Settings, avatars and optionally the last 100 messages are stored in `%LOCALAPPDATA%\MuseTogether\Avatars`. Turning off chat storage deletes local history and disables song memories. The app never resends past messages.

<a id="build"></a>

## Build from source

Use the .NET 8 SDK on Windows. The app uses WPF, the Windows SDK, NAudio.Wasapi 2.2.1 and [Whisper.net](https://github.com/sandrohanea/whisper.net) 1.9.0.

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o dist/build
& .\dist\build\MuseTogether.exe --test --probe | Out-String
Get-Content test-result.txt
```

Tests use simulated data and temporary folders. `--probe` checks system interfaces without capturing audio. Optional speech tests need local samples. For basic transcription in a source build, place [ggml-small-q5_1.bin](https://huggingface.co/ggerganov/whisper.cpp/blob/c521a4b02f422512d734391fdf08bb08c0862f68/ggml-small-q5_1.bin) beside the EXE. The app verifies its SHA-256 on load.

Original code is licensed under [MIT](../LICENSE). Third-party components and models retain their own licenses. See [third-party notices](../THIRD-PARTY-NOTICES.md) and the `licenses` folder in the portable build.
