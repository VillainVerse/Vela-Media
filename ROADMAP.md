# Roadmap

Each item names the seam it plugs into, so features land without reworking existing code.

## v0.1 — Core playback
- [x] Open files (dialog, drag-and-drop, command-line argument)
- [x] Play / pause / stop, seek bar, ±5 s and ±30 s skips
- [x] Volume and mute, persisted between sessions
- [x] Fullscreen with auto-hiding controls
- [x] Keyboard shortcuts, mouse-wheel volume, double-click fullscreen
- [x] Dark theme with dark title bar
- [x] Audio-only view, error banner

## v0.2 — Playlists & session
- [x] Play queue: next/previous, shuffle, repeat (off / all / one), queue side panel
  - `Core/Playlist/PlayQueue` (pure logic, unit-tested); `MainViewModel` advances it on `PlaybackState.Ended`
  - Multi-select open dialog; dropping files or folders replaces the queue, dropping on the queue panel appends
  - Folders expand recursively in natural order (`MediaSources.Expand`, `NaturalStringComparer`)
  - Unplayable items are skipped with a toast until every item has failed
- [x] Resume where you left off (`ResumeTracker`, 200 entries; only files ≥ 5 min, between 10 s in and the last 15 s / 5 %)
- [x] Recent files: menu next to Open and a list on the welcome screen (`RecentFiles`, 10 entries; missing files drop out)
- [x] Single instance: a second launch forwards its files over a per-user named pipe (`Services/SingleInstance`); Explorer multi-file opens within 1.5 s are batched into one queue
- Settings schema 2 (shuffle, repeat, recent files, resume points); schema 1 files migrate automatically

### v0.2 follow-ups
- [x] Expand dropped folders off the UI thread (`MediaSources.ExpandAsync`, command line included)
- [x] Persist the queue between sessions (settings schema 8, `Queue` / `QueueIndex`; missing files drop out on restore)
- [x] Reorder queue entries by drag (`PlayQueue.Move`, shuffles keep their order)
- [x] Verify resume end-to-end with long media (tested with a 6-minute file across restarts)

## v0.3 — Tracks & subtitles
- [x] Audio and subtitle track switching: CC button menu, B / V to cycle
  - `IPlaybackEngine` exposes `AudioTracks` / `SubtitleTracks` (`MediaTrack`), `Select*Track` and `TracksChanged`
  - VLC: track descriptions refresh on ES added / deleted / selected; `AddSlave` for external files
- [x] Auto-load subtitle files next to the video (libvlc sub-autodetect); add more via the CC menu or drag-and-drop (`MediaFileTypes.SubtitleExtensions`)
- [x] Audio and subtitle delay: J / K and G / H in 50 ms steps, shown and reset from the CC menu; reset per file
- [x] Playback speed 0.25×–3× (`PlaybackRates`): speed button menu, [ / ] / =; carries over between files
- Fixed: replaying a file after it ended did nothing (libvlc keeps the finished input alive; `Play()` now stops it first)

### v0.3 follow-ups
- [x] Remember preferred audio / subtitle language across files (settings schema 12 `PreferredAudioLanguage` / `PreferredSubtitleLanguage`; replaying a file also restores its exact tracks via `SceneState`)
- [x] Keep added subtitle files and delays when a file restarts (replay, repeat-one — `MainViewModel.PlayCurrent` captures the scene and `RestoreScene` re-applies it)
- [x] Persist playback speed between sessions (settings schema 6)
- [x] Test switching between multiple audio tracks with real multi-audio media (2-audio / 2-subtitle MKV; language preference restored after restart, subtitle track and +100 ms delay kept across stop → play)
- [x] Friendlier track names (`Core/Playback/TrackLabels`: "Japanese Audio (2ch LC-AAC) - [Japanese]", "UND • MPGA" instead of bare track numbers)

## v0.4 — Look & feel
- [x] Mini-player / always-on-top compact mode (Ctrl+Shift+Z): 420×250, hidden from the taskbar, back to the previous size and position on exit
- [x] Theme switching: `Themes/Colors.Light.xaml` with the same resource keys; `Services/ThemeManager` swaps the palette dictionary at runtime; persisted (settings schema 3)
- [x] Album art and metadata for audio (TagLibSharp): cover art, title, artist, album in the audio view
- [x] Remappable shortcuts: `ShortcutsWindow` edits any command; user overrides live in settings `Shortcuts` (`Core/Input/DefaultShortcuts` holds the defaults)
- [x] Video controls overlay in fullscreen: the transport bar becomes a floating pill over the video and auto-hides while playing
- [x] Screenshot of the current frame (Ctrl+Z, `IPlaybackEngine.TakeSnapshot`): saved as `<name>-yyyyMMdd-HHmmss.png` next to the media
- Fixed: .NET 10 `KeyGesture` rejects letter-only shortcuts, which left those rows blank in the shortcuts dialog

### v0.4 follow-ups
- [x] Control tooltips follow remapped keys (`Input/ShortcutTooltip` refreshes on `ShortcutService.Changed`)
- [x] Mini player: remembers its size and position between sessions (settings schema 6, `MiniPlayerBounds`)
- [x] Screenshot: pick a target folder instead of saving next to the media (Settings → Screenshot folder…, settings schema 8; defaults to the media's folder)
- [x] Accessibility pass over the fullscreen pill — Tab / Shift+Tab hand focus into the pill (the video overlay is its own window, so `PlayerControls.FocusFirst` re-asserts tab stops and the host activates the overlay), buttons and sliders join a cycling tab ring with the `KeyboardFocusRing` style, auto-hide pauses while the bar has focus, and every control keeps its automation name

## v0.4.5 — Personalization
- [x] Five themes — Dark, Light, Midnight, Mocha, Moss (`Themes/Colors.*.xaml`, names and previews in `Themes/ThemeCatalog`)
- [x] Five independent accent colors — Blue, Violet, Teal, Amber, Rose (`Themes/Accents.*.xaml`), combinable with any theme
- [x] `Services/ThemeManager` swaps the palette and accent dictionaries at runtime; title bars follow `ThemeCatalog.IsDark`
- [x] Appearance dialog (gear → Appearance…): theme preview cards and accent swatches, applies instantly, persisted (settings schema 4, `AccentColor`)
- [x] Welcome and audio views vertically centered; accent-tinted halo behind the empty-state icon; soft shadow on the cover art

### v0.4.5 follow-ups
- [x] Custom accent color picker — a sixth "Custom" swatch opens hue / saturation / lightness sliders with a live preview, committed on drag end and persisted as `CustomAccent` (schema 12)
- [x] High-contrast theme and a "Follow Windows" option (`AppTheme.System` tracks the Windows app theme, `HighContrast` switches the palette whenever Windows reports high contrast)
- [x] Short fade when switching themes instead of an instant swap (`ThemeManager` animates the window opacity through the dictionary swap)

## v0.4.6 — Layout styles and icon sets
- [x] `AppearanceStyle` dimension — Classic, Aurora (default), Neo — independent of theme and accent; persisted as `Style` (settings schema 5)
- [x] Vector icon system: `Controls/IconShape` draws geometry from the active `Themes/Icons.*.xaml` set on a 24×24 grid, so controls carry an icon *name* (`Tag`/`Icon`) instead of a font glyph
- [x] Three hand-drawn icon sets: Classic (solid transport shapes), Aurora (thin 1.6 px line work), Neo (bold 2.6 px strokes)
- [x] Three layout dictionaries (`Themes/Style.*.xaml`): Classic keeps the flush dock and round buttons; Aurora floats a rounded dock and queue card with a glowing primary button and pill sliders; Neo runs edge-to-edge with an accent rule, square buttons and a rectangular slider thumb
- [x] `ThemeManager` applies palette + accent + style + icons together and raises `AppearanceChanged` so self-drawn icons refresh; the dialog gains a Layout section with sketch cards

### v0.4.6 follow-ups
- [x] Tooltips still name the default key after a remap (see v0.4 follow-ups)
- [x] Aurora/Neo variants for dialogs and menus — per-style `MenuChromeStyle` / `MenuItemChromeStyle` and `DialogAccentRuleVisibility`: Aurora floats a glass rounded menu, Neo squares the menu with an accent top rule and gives dialogs the accent titlebar and flush action bar, Classic keeps the rounded card
- [x] Per-style window tuning — `WelcomeHaloOpacity`, `CornerTicksVisibility` and the control-bar styles: Aurora dims the halo, Neo draws corner ticks and runs the bar edge-to-edge


## v0.5 — Library
- [x] Watched folders scan into a media library (`Core/Library`, SQLite at `%AppData%\VELA-Media\library.db`; folders persisted as settings schema 9)
- [x] Browse by artist / album / folder, search by title, artist or album; play a row and the visible list becomes the queue
- [x] Incremental launch scan (size + modified time), quiet toasts for changes, add/remove folder and rescan from the panel or the settings menu
- [x] Network streams: "Open URL" dialog (`MediaItem` already supports URLs)

### v0.5 follow-ups
- [x] Cover thumbnails in library rows — scans store a 96 px JPEG in the index (`Artwork` column, migrated in place)
- [x] All / Music / Videos filter, sort by title, artist, duration or recently added, and an A–Z jump strip for libraries of 100+ items (Title sort only)
- [x] Watch mode: a debounced `FileSystemWatcher` per folder (`Services/LibraryWatcher`) triggers the normal incremental scan when a burst settles, so adds, deletes, renames and buffer overflows all resync; events that land mid-scan queue one follow-up pass

## v0.5.1 — Chrome-less windows
- [x] Mini player always renders without a title bar and drags from anywhere
- [x] Optional borderless main window (gear → Borderless window, settings schema 10) with `WindowChrome` resize borders, a top drag strip and double-click to maximize
- [x] Minimize / maximize-restore / close overlay in the top-right, shown while the pointer is over the window; reconciled with fullscreen and mini-player transitions
- [x] Custom in-app caption bar (brand, title and minimize / maximize-restore / close) so the window is chrome-less in every mode, with double-click to maximize and drag-to-move
- [x] Default accent changed to the app icon's pink — a new Pink preset sampled from the icon's play blade (#C83A9E), listed first in the Appearance dialog; compact mini player stays chrome-less

## v0.5.2 — Visual effects & audio-only view
- [x] Four spectrum-driven effects for the audio view — Bars, Ring, Wave and Orbits — drawn in `Controls/SpectrumView` with time-based attack/release smoothing and the current accent colour
- [x] Shuffle mix: cycles Bars → Ring → Wave → Orbits every 15 s; pick any effect individually or shuffle from the settings menu or with `E`; choice persists (settings schema 11)
- [x] Live spectrum from NAudio WASAPI loopback (`Services/SpectrumSource`, 2048-sample FFT → 28 log bands), running only while an effect is on screen and playback is playing or paused; capture releases the device when idle
- [x] Audio-only view for videos (`A` or the Film button): now-playing panel, cover art and effects instead of the picture, without interrupting playback; greyed out for audio files where it is already the default

## v1.0 — Distribution
- [x] App icon and branding for VELA-Media (`tools/make-icon.ps1` draws every .ico size)
- [x] About dialog: version, copyright, third-party components (`THIRD-PARTY-NOTICES.md`)
- [x] Crash logging to `%AppData%\VELA-Media\logs` (daily files, 14-day retention) plus a friendly error dialog; libvlc load failures explain how to recover
- [x] Shortcut-aware tooltips on all transport controls, including the welcome-screen hint
- [x] Persist playback speed and mini-player bounds (settings schema 6)
- [x] Remember the main window's size and position (settings schema 7, clamped to the current desktop)
- [x] Screen-reader and automation names on icon-only controls and sliders
- [x] "Start over" action on the resume toast (`RestartCurrent` forgets the resume point and seeks to 0)
- [x] Self-contained win-x64 ZIP (`tools\package.ps1` → `dist\VELA-Media-<version>-win-x64.zip`, includes README and notices)
- [x] Inno Setup 6 script with file associations for every `MediaFileTypes` extension (`tools\installer\VELA-Media.iss`; compile with `tools\package.ps1 -Installer`; compiled with Inno Setup 6.7.3 into `dist\VELA-Media-1.0.0-win-x64-setup.exe` — unsigned until a certificate is configured)
- [x] CI: build + test on push (`.github/workflows/build.yml`)
- [ ] Auto-update (Velopack), driven by `<Version>` in `Directory.Build.props`
- [x] Per-architecture builds: `VelaMedia.App.csproj` selects the matching native libvlc from `RuntimeIdentifier` (x64 stays the default), `tools\package.ps1 -Runtime win-arm64` produces the ARM64 ZIP, the installer picks its `ArchitecturesAllowed` from `-DArch`, and CI publishes both runtimes as artifacts
- [x] Code signing support in `tools\package.ps1`: PFX + password or a Windows-store thumbprint, SHA-256 with an RFC 3161 timestamp, signature verified after signing; releases stay unsigned until `VELA_SIGN_*` is set — no certificate or signtool is available in this environment, so a signed build has not been produced yet

## v1.1 — Premium interface
- [x] Shared design tokens: window gradient, glassy surface gradients, elevated cards, hairlines, accent gradients, soft glow and accent washes in all five palettes; every accent ships a gradient, a soft wash and a radial glow
- [x] Typography scale: display face for headlines, overline labels, tabular time text, chips
- [x] Welcome screen: brand mark in a halo, "Everything plays here." headline, gradient call-to-action with hover lift, recent files in a floating card
- [x] Audio view: cover art floating in an accent halo with a display-sized title, artist line and album/duration chips
- [x] Player bars: gradient-filled sliders with ring thumbs; floating glass dock (Aurora), hairline rule (Classic), accent-ruled edge-to-edge bar (Neo); glowing primary play button with hover scale
- [x] Queue: numbered rows with a current-track accent bar and play marker, hover-revealed remove button, branded empty state
- [x] Dialogs: gradient backdrops, display headings, gradient primary buttons; Appearance cards preview each theme with its real gradient
- [x] Motion: hover lift on hero and primary buttons, animated toast entrance, accent scrollbars

## v1.2 — Video modes & polish
- [x] Aspect ratio (auto / 16:9 / 4:3 / 1:1 / 2.35:1), zoom (fit / 125 % / 150 % / 200 %) and rotation (90° steps) from the tracks menu's Video section, with a single "Reset video modes" entry; rotation swaps in a fresh LibVLC instance and forces software decoding (libvlc 3 builds the transform filter only from instance options, and the filter rejects DX11 hardware frames), resuming the current position and pause state
- [x] Deinterlace toggle (off / auto / blend / linear / yadif) applied live via `MediaPlayer.SetDeinterlace`
- [x] Hardware decoding setting (Auto / Software, schema 13) plus automatic fallback: decoder warnings in the libvlc log or a startup error retry the media in software once and raise a toast ("Hardware decoding failed, switched to software")
- [x] Seek-bar hover previews: a hidden `HwndSource` hosts a second libvlc player that snapshots the frame under the pointer (10 s buckets, 5 s under a minute, cached in `%TEMP%\VELA-Media\previews`); the popup shows the still with a time label in both the docked bar and the fullscreen pill
- [x] Visualizer effects use their own `VisualizerBrush` per accent so the spectrum reads deeper than the interactive accent on busy artwork
- [x] Dialog keyboard defaults: Enter confirms (Open URL, Shortcuts Apply), Escape cancels in every dialog

## Architecture seams
| Need | Where |
|---|---|
| Different playback backend (e.g. mpv) | New `VelaMedia.Engine.*` project implementing `IPlaybackEngine`; swap the DI registration in `App.xaml.cs` |
| New user action | Add to `PlayerCommand`, handle in `MainViewModel.Execute`, add a default to `DefaultShortcuts` |
| New persisted preference | Add to `AppSettings`, bump `CurrentSchemaVersion`, migrate in `JsonSettingsStore` |
| New supported format | `MediaFileTypes` extension sets (dialog filter and drag-drop follow automatically) |
| New service | Interface in Core (or App if UI-bound), register in `App.ConfigureServices` |
