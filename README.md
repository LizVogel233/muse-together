# Muse Together · Listen Together

[简体中文](README.zh-CN.md) · **[Download for Windows x64](https://github.com/LizVogel233/muse-together/releases/latest)** · [User guide](docs/guide.en.md) · [MIT license](LICENSE)

**Chat with Meta Muse while you listen to music or follow the dialogue in a video.** Podcasts, live streams and game sounds work too. Whether you use a player or a browser, you can keep talking with the same Muse.

Muse Together analyzes your default Windows audio output locally. Muse follows along through the playback details, spectrograms and transcript excerpts you choose to share. The app shares no raw audio or video frames.

![Two cats wearing headphones sit on either side of a record beside a sample conversation](docs/listening.en.png)

## What can you do together?

- **Chat as you listen.** Leave a message or let Muse write first. Turn on **Share a memory from this song** so Muse can pick up where you left off when the same song plays again.
- **Control playback.** Follow the active player or select one yourself. See cover art, skip tracks, pause and drag the progress bar when the player supports it.
- **Explore the sound.** See the last 12 seconds on a spectrogram or turn on local transcription with automatic language detection to follow dialogue or vocals. Transcripts can lag or contain errors.
- **Make the room yours.** Pick a GIF avatar and one of four color themes, drag the divider to resize chat or press `F11` for full screen.

The interface and setup instructions are available in Chinese, English, Japanese, Korean, Spanish, French, Russian and German.

## Quick start

1. **Extract and run.** On Windows 10 version 2004 or later (x64), download and extract the full archive ending in `win-x64.zip` and run `MuseTogether.exe`. The package includes .NET 8 and Whisper Small.
2. **Play something.** Try Spotify, NetEase Cloud Music, VLC or a video in your browser. Turn on **Analyze audio** to see a local spectrogram even when the player provides no title or progress.
3. **Connect Muse.** Select **Copy setup for Muse**, review what you’ll share and paste the full instructions into your existing desktop Muse chat. When upgrading, use **Copy setup again**. You don’t need your own server or domain.

**Requirements for chat.** Desktop Muse needs local file access and scheduled tasks. Setup asks Muse to link an ongoing listening Goal to a Schedule that checks every 2 minutes. Confirm the actual settings in Muse. Replies may take time.

**Before sharing.** Selecting a player affects playback details and controls only. Analysis and transcription still use the default audio mix, which can include calls and notifications. The app never opens your microphone or saves raw audio. Muse may process shared text and images in the cloud.

[More screenshots and settings](docs/guide.en.md) · [Missing replies?](docs/guide.en.md#recovery) · [Build from source](docs/guide.en.md#build) · [Third-party notices](THIRD-PARTY-NOTICES.md)

This independent community project is not affiliated with Meta.
