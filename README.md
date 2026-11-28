# VELA-Media

A Windows desktop media player for video and music, built with C# / WPF on .NET 10 and the VLC engine (LibVLCSharp), so it plays practically any format: MKV, MP4, HEVC, AV1, FLAC, AC3, and more.

## Install

Download `VELA-Media-<version>-win-x64.zip` from Releases (or build it, below), extract it anywhere and run `VELA-Media.exe`. On ARM64 devices use the `win-arm64` ZIP instead. The package is self-contained, so the .NET runtime does not need to be installed.

The repository also ships an [Inno Setup 6](https://jrsoftware.org/isdl.php) script with file associations for every supported video and audio format from `MediaFileTypes`. It adds VELA-Media to the "Open with" menu and leaves the current default player alone.

## Build & run

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet build
dotnet run --project src/VelaMedia.App
dotnet run --project src/VelaMedia.App -- "C:\path\to\video.mkv" "C:\path\to\music folder"
dotnet test
```

Package a release:

```powershell
powershell -ExecutionPolicy Bypass -File tools/package.ps1                            # dist\VELA-Media-<version>-win-x64.zip
powershell -ExecutionPolicy Bypass -File tools/package.ps1 -Runtime win-arm64        # ARM64 ZIP
powershell -ExecutionPolicy Bypass -File tools/package.ps1 -Installer                # + setup.exe (requires Inno Setup 6)
```

To sign the release (exe, and the installer with `-Installer`), point the script at a certificate and let it use signtool.exe from the Windows SDK. SHA-256 with an RFC 3161 timestamp is used; the signature is verified after signing.

```powershell
$env:VELA_SIGN_PFX = 'C:\certs\VELA-Media.pfx'
$env:VELA_SIGN_PFX_PASSWORD = 'secret'
# or: $env:VELA_SIGN_THUMBPRINT = 'AB12…'  (certificate from the Windows certificate store)
powershell -ExecutionPolicy Bypass -File tools/package.ps1 -Installer
```

Without those variables the package builds unsigned; `-Sign` turns the missing certificate into an error instead.

The version comes from `<Version>` in `Directory.Build.props`; `tools/make-icon.ps1` regenerates the app icon from scratch.

## Features

- Plays files, multiple selections and whole folders (recursive, natural order) as a queue
- Queue panel with shuffle, repeat (off / all / one), remove, drag-to-reorder and append-by-drop; the queue and current track come back after a restart
- Resumes long files (5 min or more) where you left off, with a "Start over" option in the toast
- Recent files menu and welcome-screen list
- Single instance: opening more files from Explorer adds them to the running window
- Audio and subtitle track switching (CC button), with audio and subtitle delay
- Tracks get friendly names ("Japanese Audio (2ch LC-AAC) - [Japanese]", "UND • MPGA"), and the audio / subtitle language you pick is applied again on later files
- Replaying a file (stop → play, restart, repeat-one) brings back its chosen tracks, added subtitle files and delays
- Subtitles next to the video (same name, e.g. `movie.srt` or `movie.en.srt`) load automatically; add others from the CC menu or by dropping a `.srt` / `.ass` / `.vtt` file on the video
- Playback speed from 0.25× to 3× (speed button)
- Album art, title, artist and album for audio files
- Seven themes — Dark, Light, Midnight, Mocha and Moss, plus "Follow Windows" (tracks the Windows light/dark setting and high-contrast mode) and "High contrast" — six accents (Pink is the default and matches the app icon, plus Blue, Violet, Teal, Amber and Rose) or a custom accent picked with hue / saturation / lightness sliders, and three layout styles (Classic, Aurora, Neo) with matching hand-drawn icon sets, combinable freely and switched live from the Appearance dialog (gear → Appearance…); theme changes cross-fade, and the dialog and menus follow the layout style too; remembered between sessions
- A premium finish shared by every combination: cinematic backdrop with a soft accent glow, gradient transport dock and progress, display-font headlines, a branded welcome screen, cover art floating in a halo, numbered queue rows with a current-track highlight, and animated hover states; the Appearance dialog previews each theme with its real gradient
- Compact always-on-top mini-player (Ctrl+Shift+Z), restored to its previous size and position; the main window reopens at its last size and spot too
- Chrome-less windows: the main window draws its own caption bar (brand, current title, and minimize / maximize-restore / close buttons) and the mini player has no title bar at all; an optional borderless mode (gear → Borderless window) swaps the caption bar for a slim draggable top strip, with overlay window buttons on hover
- Fullscreen playback with a floating control bar over the video that hides while playing; Tab and Shift+Tab walk its buttons and sliders with a visible focus ring, and the bar stays up while it has keyboard focus
- Screenshot of the current frame, saved next to the media file or in a folder you pick (gear → Screenshot folder…)
- Library panel (Ctrl+L): point it at folders and it indexes movies and music into a local SQLite database, browsable by song, artist, album or folder and searchable by title, artist or album; it rescans quietly on launch and only reads files that changed, updates live as files are added or removed, shows cover-art thumbnails, filters to All / Music / Videos, sorts by title, artist, duration or recently added, and adds an A–Z jump strip once the list passes 100 items
- Network streams from the Open URL dialog (gear → Open URL…): http, https, rtsp, rtmp and more
- Live audio visual effects on the now-playing view: Bars, Ring, Wave and Orbits drawn from the actual spectrum (WASAPI loopback + FFT), or a Shuffle mix that rotates through all four every 15 s; choose one from the settings menu or cycle with E, and it is remembered between sessions
- Audio-only view for videos (A or the Film button): shows the now-playing panel, cover art and effects instead of the picture while the video keeps playing — handy for music videos and concerts
- Video modes from the tracks menu: aspect ratio (auto / 16:9 / 4:3 / 1:1 / 2.35:1), zoom (fit / 125 % / 150 % / 200 %), 90° rotations and deinterlacing (auto / blend / linear / yadif), with one entry to reset them all
- Hardware decoding is automatic; if the GPU decoder fails, playback retries in software and says so. It can also be forced off for every new file from the settings menu
- Hovering the seek bar previews the frame at that position in a small poster above the bar, in both the docked bar and the fullscreen pill
- Editable keyboard shortcuts: remap any command in the settings menu (gear → Keyboard shortcuts…)

## Shortcuts

All of these can be remapped from the settings menu; the table shows the defaults.

| Key | Action |
|---|---|
| Space | Play / pause |
| Left / Right | Seek 5 s |
| Ctrl+Left / Ctrl+Right | Seek 30 s |
| Up / Down, mouse wheel | Volume |
| M | Mute |
| N, PageDown, Media Next | Next item |
| P, PageUp, Media Previous | Previous item (restarts the current one after 3 s) |
| S | Shuffle |
| L | Cycle repeat |
| Q | Show / hide queue |
| Ctrl+L | Show / hide library |
| B | Next audio track |
| V | Next subtitle track (includes off) |
| [ / ] | Slower / faster |
| = | Normal speed |
| J / K | Audio delay −/+ 50 ms |
| G / H | Subtitle delay −/+ 50 ms |
| F, F11, Alt+Enter, double-click | Fullscreen |
| Esc | Exit fullscreen |
| Ctrl+O | Open files |
| Ctrl+Z | Screenshot |
| Ctrl+Shift+Z | Mini player |
| E | Cycle visual effects (off → bars → ring → wave → orbits → shuffle mix) |
| A | Audio-only view (videos only) |

## Project layout

```
src/
  VelaMedia.Core/       UI-free logic: IPlaybackEngine, MediaItem, play queue, session, settings, commands
  VelaMedia.Engine.Vlc/ IPlaybackEngine implemented with LibVLCSharp
  VelaMedia.App/        WPF UI (MVVM, CommunityToolkit.Mvvm, DI)
tests/
  VelaMedia.Core.Tests/ xUnit tests for Core
```

Settings are stored in `%AppData%\VELA-Media\settings.json`, the library index in `%AppData%\VELA-Media\library.db`, and daily logs (kept for 14 days) go to `%AppData%\VELA-Media\logs`.

See [ROADMAP.md](ROADMAP.md) for planned features and where each one plugs in.
