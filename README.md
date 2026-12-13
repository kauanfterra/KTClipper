<p align="center">
  <img src="src/KTClipper/Assets/ktclipper.png" width="96" alt="KTClipper logo" />
</p>

<h1 align="center">KTClipper</h1>

<p align="center">
  A fast, good-looking Windows app for saving YouTube videos as MP4 or audio as MP3.
</p>

<p align="center">
  <a href="https://github.com/kauanfterra/KTClipper/actions/workflows/build.yml"><img src="https://github.com/kauanfterra/KTClipper/actions/workflows/build.yml/badge.svg" alt="Build" /></a>
  <a href="https://github.com/kauanfterra/KTClipper/releases/latest"><img src="https://img.shields.io/github/v/release/kauanfterra/KTClipper" alt="Latest release" /></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10" />
  <img src="https://img.shields.io/badge/platform-Windows-0078D4" alt="Windows" />
</p>

<p align="center">
  <img src="docs/demo.gif" width="820" alt="KTClipper: pasting a link, previewing the video and downloading it" />
</p>

## Features

- **Paste and preview.** Paste a link (or copy it before opening the app) and see the thumbnail, title, channel and length right away.
- **MP4 or MP3.** Choose the video quality, from 144p up to 4K when the video offers it, or save just the audio.
- **Download queue.** Run up to 5 downloads at once, with live speed and time left, plus cancel and retry.
- **History.** Find past downloads, search them, and open the file or its folder.
- **Hand-built interface.** Custom window, dark and light themes, smooth animations and progress on the taskbar icon. No UI library: every style is written in this repository.
- **Friendly errors.** A dropped connection, a private video or a folder you can't write to gets a clear message and a way to fix it, never a crash.
- **FFmpeg setup in one click.** If FFmpeg isn't installed, KTClipper offers to download it for you.

## Download

Grab `KTClipper-win-x64.zip` from the [latest release](https://github.com/kauanfterra/KTClipper/releases/latest), unzip it and run `KTClipper.exe`. Nothing else needs to be installed.

## Build from source

Requirements: Windows 10 or 11, and the [.NET 10 SDK](https://dotnet.microsoft.com/download) (Visual Studio 2026 includes it).

```bash
git clone https://github.com/kauanfterra/KTClipper.git
cd KTClipper
dotnet test                              # run the unit tests
dotnet run --project src/KTClipper       # start the app
```

Or open `KTClipper.slnx` in Visual Studio and press F5.

## How it's built

The app is split into two projects so the logic can be tested without any UI:

```mermaid
flowchart LR
    subgraph UI["KTClipper (WPF, MVVM)"]
        Views["Views<br/>XAML pages and themes"] --> VMs["ViewModels<br/>CommunityToolkit.Mvvm"]
    end
    subgraph Core["KTClipper.Core (no UI)"]
        Queue["DownloadQueue<br/>concurrency, cancel, retry"]
        Yt["YoutubeService<br/>preview and download"]
        Store["Settings and History<br/>JSON in %LocalAppData%"]
        Links["LinkParser and FileNameHelper"]
    end
    VMs --> Queue
    VMs --> Store
    VMs --> Links
    Queue --> Yt
    Yt --> YE["YoutubeExplode"]
    Yt --> FF["FFmpeg"]
```

| Folder | What's inside |
| --- | --- |
| `src/KTClipper.Core` | Link parsing, safe file names, the download queue, YouTube access, settings and history storage |
| `src/KTClipper` | The WPF app: window, pages, view models, themes and converters |
| `tests/KTClipper.Tests` | xUnit tests for everything in Core |

Some details worth a look:

- **`DownloadQueue`** limits how many downloads run at once, reserves output file names so two copies of the same video never overwrite each other, and deletes partial files when a download is canceled or fails.
- **`YoutubeService`** prefers H.264 video and AAC audio in MP4 so FFmpeg can copy the streams instead of re-encoding them, which makes MP4 downloads much faster.
- **`ThemeManager`** swaps a single color dictionary at runtime. Every brush is a `DynamicResource`, so the whole app recolors instantly.

## Tech stack

C# 14 / .NET 10, WPF, [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), [YoutubeExplode](https://github.com/Tyrrrz/YoutubeExplode), [FFmpeg](https://ffmpeg.org), xUnit and GitHub Actions.

## Responsible use

KTClipper is a personal portfolio project, made for learning. Use it only for videos you own, that are in the public domain or under a license that allows downloading, or that you have permission to save. Respect YouTube's [Terms of Service](https://www.youtube.com/t/terms) and the rights of creators.

KTClipper is not affiliated with or endorsed by YouTube or Google.

## Credits

- [YoutubeExplode](https://github.com/Tyrrrz/YoutubeExplode) by Oleksii Holub (LGPL-3.0)
- [FFmpeg](https://ffmpeg.org), downloaded at runtime from [gyan.dev](https://www.gyan.dev/ffmpeg/builds/)
- Icons from Segoe Fluent Icons, included with Windows

## License

[MIT](LICENSE) © 2026 kauanfterra
