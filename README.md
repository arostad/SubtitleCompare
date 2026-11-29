# Subtitle Compare

<img src="src/SubtitleCompare.App/Assets/app.png" width="180" align="left" alt="Subtitle Compare">

Windows app for comparing subtitle tracks inside an MKV (or similar container).<br>
Drop a file on the window, pick up to three tracks, and compare them side by side.

App carefully directed by [Andy Rostad](https://github.com/arostad).  Released under the [MIT License](https://github.com/arostad/SubtitleCompare/blob/main/LICENSE).

<br clear="all">

## Features

- **Three compare panes.** Each column has its own track dropdown, including `(none)` so you can compare two tracks or look at one alone.
- **Drop or Open.** Accepts `.mkv`, `.mka`, `.mks`, `.mp4`, and `.m4v`. `Ctrl+O` opens a file picker.
- **Timestamp alignment.** Cues are lined up by overlapping start/end times, not by cue number, so tracks that split lines differently still sit on the same row.
- **Word-level diffs.** Shared wording stays plain. Changed words are highlighted, wording unique to one track is marked, and a missing cue shows a muted “no cue” row instead of a loud empty hole.
- **Key.** Button next to About. Opens a little legend for those compare colors — same, changed, only here, and the muted no-cue row.
- **Jump differences.** Previous / Next difference buttons, plus `F7` / `F8`.
- **Synced scrolling.** All three columns move together.
- **SDH.** If a track looks like SDH, a small note shows up under its dropdown:
  - hearing-impaired flag and/or an SDH-style title (`SDH subtitle track (determined from track title & flag)`, or title-only / flag-only)
  - otherwise a text scan for a lot of `[brackets]`, `(parentheses)`, or music notes (`Potential SDH subtitle track detected`)
- **Forced.** Same idea for forced tracks (`Forced subtitle track (determined from track flag)`, and so on). A track can be both SDH and forced.
- **Light and dark.** Sun/moon button next to About toggles Light/Dark, overrides the OS, and persists in `%LOCALAPPDATA%\SubtitleCompare\theme.txt`. First run follows Windows until you click.
- **In-app updates.** On launch (and from About → Check for updates) the app offers to update and restart. An installed copy runs the new installer quietly; the portable exe replaces itself.
- **Image-track OCR.** PGS (Blu-ray) tracks are OCR'd on device with Tesseract (a few cues at a time, so a long track does not sit on one core) and then compared like any text track. The first time a language is used, the app downloads that trained data into `%LOCALAPPDATA%\SubtitleCompare\tessdata`. Results can be imperfect, especially with stylized or outlined fonts. VobSub and DVB are still image-only.
- **Busy status.** Changing one track leaves the other columns alone, and the grid updates as soon as a pane lands. While a column is busy, the overlay and the bottom bar say what it is doing (pulling a track, reading an SRT, parsing PGS, downloading OCR data, OCR 120 / 800) and name the busy panes A/B/C, plus a combined percent when those columns have real totals. Idle stays the short row/diff count.

## Requirements

`ffmpeg` and `ffprobe` must be on PATH. If a new PC does not have them:

```
winget install Gyan.FFmpeg
```

The app also pops a dialog if FFmpeg is missing, with an Install FFmpeg button (opens a visible winget console) and a copyable command. Then open a new PowerShell window or restart the app if PATH did not refresh.

## Download

**Installer (recommended):** download `SubtitleCompare-Installer-v<version>.exe` from the [latest release](https://github.com/arostad/SubtitleCompare/releases/latest) and run it. It installs for your Windows account only, into `%LOCALAPPDATA%\Programs\SubtitleCompare`, and adds Start Menu and Desktop shortcuts. Remove it from Settings → Apps → Installed apps; the uninstaller asks whether to also remove your settings.

**Portable:** [SubtitleCompare-Portable.exe](https://github.com/arostad/SubtitleCompare/releases/download/latest/SubtitleCompare-Portable.exe) is the same app as a single file (about 160 MB). Put it anywhere and run it.

Every version also has its own permanent release (for example `v1.1.33`) with the same two downloads.

If you installed an older version with the PowerShell install script, the installer takes it over: it removes the old copy and shortcuts and keeps your settings.

## Updates

Use **Update** in the app when it says a new version is available.

## Use

Drop an `.mkv` (or Open…). Each pane picks a subtitle track. PGS image tracks are OCR'd (first use may download language data). `F7` / `F8` jump differences.
