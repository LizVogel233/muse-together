# Muse Together

A Windows listening room for you and your existing Meta Muse chat. Two headphone-wearing cats, a spinning record, and a conversation that follows the song. This independent community project has no affiliation with Meta.

**[Download for Windows x64](https://github.com/LizVogel233/muse-together/releases/latest)** · [中文](README.md) · [MIT license](LICENSE)

![Listening room with sample music and messages](docs/listening.png)

## Upgrading

Extract the full new package, select **Copy setup again** and send the instructions once in your existing Muse chat. Setup requests one ongoing Goal linked to one Schedule that checks every 2 minutes. Check which task was updated, whether it is enabled and when it will run next. Replacing the app alone leaves the existing schedule unchanged.

A finished check, a quiet session or an offline PC leaves the Goal open. If linking or this interval is unsupported, check the actual schedule in Muse. The same flow is available in Chinese, English, Japanese, Korean, Spanish, French, Russian and German.

## Get started

1. On Windows 10 version 2004 or later (x64), extract the entire `win-x64.zip` and open `MuseTogether.exe`. Keep the model and `runtimes` alongside the executable. The unsigned portable build includes .NET 8 and the multilingual Whisper Small model.
2. Play music in an app that supports Windows media sessions. Cover art, controls and seeking depend on the player. Explore the four themes, GIF avatars and local spectrum without connecting Muse.
3. For chat, use a desktop Muse with local file access and scheduled tasks. Review sharing options before confirming first-time setup. Paste the copied instructions once into your existing Muse chat. Grant read/write access only to `%USERPROFILE%\MuseTogether\Live`. No public connector, domain or personal server is required.
4. Check that Muse has enabled a single recurring task for that folder. The task follows the current session automatically. A receipt means the task checked in. A reply is separate.

## Important notes

**Frequent calls may cause Muse to delay or cancel individual runs.** A `Cancelled` entry alone does not identify the cause or tell you whether the whole schedule is disabled.

If replies stop, check the original task's run history, `Enabled` switch and folder permissions in Muse. Re-enable the same task if paused. If cancellations recur, try a longer interval. Intervals above seven minutes can trigger reminders even when the task is working. Avoid duplicate schedules and repeated manual runs. The seven-minute receipt window controls reminders only. Muse Together cannot restart Muse tasks.

## Privacy and audio

- First-time setup enables sharing, audio analysis, spectrum sharing, proactive messages and automatic sharing on launch. Transcription is optional. Review your settings before restarting. To stop the schedule permanently, disable it in Muse.
- Analysis and transcription use the default system output mix, which can include calls and other apps. The app does not open your microphone or save raw audio. Local transcription can lag or make mistakes. CPU transcription requires AVX2. An enhanced model is an optional download.
- Shared files can include track details, messages, cover art, spectrum and transcript excerpts. Other apps with folder access can read them. Muse may process them in the cloud. Stopping sharing removes the live snapshot and images on normal shutdown. It cannot recall data already read.
- The interface supports English, Chinese, Japanese, Korean, Spanish, French, Russian and German.

## Build and test

Use the .NET 8 SDK on Windows.

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o dist/listen
& .\dist\listen\MuseTogether.exe --test --probe | Out-String
Get-Content test-result.txt
```

For offline transcription, place [ggml-small-q5_1.bin](https://huggingface.co/ggerganov/whisper.cpp/blob/c521a4b02f422512d734391fdf08bb08c0862f68/ggml-small-q5_1.bin) next to the executable. The app checks its SHA-256. Standard tests use simulated sessions and isolated files. Optional speech tests need separate local fixtures.

Original code is licensed under [MIT](LICENSE). See [third-party notices](THIRD-PARTY-NOTICES.md) for dependencies, models and runtimes.
