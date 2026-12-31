# Subtitle Compare

<img src="src/SubtitleCompare.App/Assets/app.png" width="180" align="left" alt="Subtitle Compare">

Windows app for comparing subtitle tracks inside an MKV (or similar container).<br>
Drop a file on the window, pick up to three tracks, and compare them side by side.

App created by [Andy Rostad](https://github.com/arostad).  Released under the [MIT License](https://github.com/arostad/SubtitleCompare/blob/main/LICENSE).

<br clear="all">

## Features

- **Three compare panes.** Each column has its own track dropdown, including `(none)` so you can compare two tracks or look at one alone.
- **Drop or Open.** Accepts `.mkv`, `.mka`, `.mks`, `.mp4`, and `.m4v`. `Ctrl+O` opens a file picker.
- **Timestamp alignment.** Rows line up by overlapping timestamps, not cue numbers.
- **Word-level diffs.** In both Dark and Light themes, gold means worded differently (the word differs from at least one other track), green means only in this track, and plain means same in every track. A gold stripe marks a row that has a difference somewhere, and a hatched “no cue” placeholder means this track has nothing at that time.
- **Key.** Button next to About. Opens a small example comparison and explains the word colors, row markers, the hatched no-cue placeholder, the scrollbar strip and the shortcuts.
- **Jump differences.** Previous / Next difference buttons, plus `F7` / `F8`.
- **Synced scrolling.** All three columns move together.
- **Scrollbar strip.** Gold, green and gray ticks show where differences are. Click the strip to jump there.
- **SDH.** If a track looks like SDH, a small note shows up under its dropdown:
  - hearing-impaired flag and/or an SDH-style title (`SDH subtitle track (determined from track title & flag)`, or title-only / flag-only)
  - otherwise a text scan for a lot of `[brackets]`, `(parentheses)`, or music notes (`Potential SDH subtitle track detected`)
- **Forced.** Same idea for forced tracks (`Forced subtitle track (determined from track flag)`, and so on). A track can be both SDH and forced.
- **Theme.** Defaults to Dark. The **Settings** button next to About opens Settings, where the Theme dropdown chooses **Dark**, **Light**, or **Auto** (follows Windows) and persists in `%LOCALAPPDATA%\SubtitleCompare\theme.txt`. Settings also has **Save debug data…**.
- **In-app updates.** On launch (and from About → Check for updates) the app offers to update and restart. An installed copy runs the new installer quietly; the portable exe replaces itself.
- **Image-track OCR.** PGS (Blu-ray) tracks are OCR'd on device with Tesseract (a few cues at a time, so a long track does not sit on one core) and then compared like any text track. The first time a language is used, the app downloads verified trained data into `%LOCALAPPDATA%\SubtitleCompare\tessdata`. Results can be imperfect, especially with stylized or outlined fonts. VobSub and DVB are still image-only.
- **Busy status.** Changing one track leaves the other columns alone, and the grid updates as soon as a pane lands. While a column is busy, the overlay and the bottom bar say what it is doing (pulling a track, reading an SRT, parsing PGS, downloading OCR data, OCR 120 / 800) and name the busy panes A/B/C, plus a combined percent when those columns have real totals. Idle stays the short row/diff count.

## Reading the comparison

The **Key** window shows a small example and explains the display in both Dark and Light themes.

- **Gold:** worded differently. The word differs from at least one other track.
- **Green:** only in this track.
- **Plain:** same in every track.
- **Gold stripe:** this row has a difference somewhere.
- **No cue (hatched):** this track has nothing at that time.
- A track can show no cue even when the dialogue exists, because files often split or time lines differently. Rows line up by overlapping timestamps, not cue numbers.
- **Scrollbar strip:** gold, green and gray ticks show where differences are. Click the strip to jump there.
- **Getting around:** F7 / F8 or Previous / Next difference: move between differences. Ctrl+O opens a file.

## Requirements

`ffmpeg` and `ffprobe` must be on PATH. If a new PC does not have them:

```
winget install Gyan.FFmpeg
```

The app also pops a dialog if FFmpeg is missing, with an Install FFmpeg button (opens a visible winget console) and a copyable command. Then open a new PowerShell window or restart the app if PATH did not refresh.

## Download

**Installer (recommended):** download `SubtitleCompare-Installer-v<version>.exe` from the [latest release](https://github.com/arostad/SubtitleCompare/releases/latest) and run it. It installs for your Windows account only, into `%LOCALAPPDATA%\Programs\SubtitleCompare`, and adds Start Menu and Desktop shortcuts. Remove it from Settings → Apps → Installed apps; the uninstaller asks whether to also remove your settings.

**Portable:** download [`SubtitleCompare-Portable.exe`](https://github.com/arostad/SubtitleCompare/releases/download/latest/SubtitleCompare-Portable.exe) and run it directly.

Every version also has its own permanent release (for example `v1.1.35`) with the same two downloads.

If you installed an older version with the PowerShell install script, the installer takes it over: it removes the old copy and shortcuts and keeps your settings.

## Updates and privacy

Use **Update** in the app when it says a new version is available.

- Update checks connect to `subtitlecompare-update-pings.dataspike.workers.dev` to fetch `version.txt`.
- Each counted update check adds to a daily count by country and region only.
- The app asks to be counted at most once per day. Its later checks that day still look for updates but are not counted.
- The IP address and User-Agent are never stored.
- To limit repeat counting, the server turns the request’s IP address into a one-way scrambled code with a key that changes every day. It keeps that code for up to one day, then deletes it.
- One internet address can add at most 20 counted checks per day.
- No identifiers, cookies, or telemetry are used.
- The automatic check can be turned off in the installer and in the About window.
- If the update server can’t be reached, the app asks GitHub for `version.txt` instead.
- Cloudflare or GitHub sees the IP address during the connection, as with any web request.
- Update files download from GitHub only after the user chooses to update.

## Use

Drop an `.mkv` (or Open…, or `Ctrl+O`). Each pane picks a subtitle track. PGS image tracks are OCR'd (first use may download language data). `F7` / `F8` or Previous / Next difference move between differences.
