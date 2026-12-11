# Changelog

All notable changes are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.2.3] - 2026-12-11

### Added
- Burn history: the clock button next to Burn (or Ctrl+H) lists every burned disc with its name, date and time. Clicking one shows its tracks in burn order with their artists and lengths, and whether it was verified. "Load this list again" puts the same files back with the titles, artists and cuts they were burned with; "Remove from history" forgets a disc. Kept in `%APPDATA%\Platter\history.txt`; test runs are not recorded.

## [0.2.2] - 2026-12-11

### Fixed
- Discs burned without a pause between tracks by 0.2.1 played only the first track on some standalone CD players (computers played them fine): the bundled cdrecord told the drive about an empty pause before each track, and the drive then marked everything after track 1 as pause. cdrecord now leaves that out (`tools/cdrecord-patches/02-gapless-cue-index0.patch`).

## [0.2.1] - 2026-12-11

### Changed
- `cdrecord`, the program that writes the disc, is now inside `Platter.exe`: no "Download" on the first start, no internet needed, one file. It is built from Jörg Schilling's source (schilytools 2021-09-18, cdrecord 3.02a10) by the project's GitHub Actions in Cygwin, as a 64-bit program with a one-line fix that lets it send commands to the drive on 64-bit Windows, and unpacked to `%LOCALAPPDATA%\Platter` on first use.
- Every release has a `cdrecord-source.zip` with the exact source of cdrecord and of the Cygwin DLL, their licences (CDDL, LGPL) and the build script.
- "Test run first" now asks "Burn the disc now?" after a good rehearsal instead of going straight on; No leaves the disc blank. The new option "Then burn without asking" keeps the old behaviour for when nobody waits at the computer.
- With a test run on, the confirmation before burning says so and tells whether Platter will ask again.
- Closing the window while burning stops cdrecord too; before, it went on writing with no window. The warning says what closing does at that moment.

### Removed
- The in-app download of cdrecord from the InfraRecorder package.

## [0.2.0] - 2026-12-11

### Changed
- Options open from a gear button next to Burn; they use Platter's own segmented buttons and switches; "Appearance: Light | Dark" replaces the dark-mode checkbox.
- One status card under the drive replaces the separate disc line, message line, progress bar and note; it is coloured by state and shows the progress while burning. The window is a little shorter.
- The drive selector is drawn by Platter too, so both themes look consistent.
- The disc name box, the list, the list buttons and Burn have rounded corners like the rest.

### Added
- A shortcuts window (F1, the button at the bottom of the options and of the trim panel, or the keyboard icon in the trim panel header) lists what the keyboard and mouse can do. Ctrl+O adds music files.
- Trimming: each track has scissors that open a trim panel with its waveform, draggable start and end handles, start/end fields, "Play start" / "Play end", "Find silence", a 2-second fade-out and Reset. The source files are never changed; only the audio written to the disc is cut. Trimmed times are shown in the accent colour.
- The trim waveform zooms with the mouse wheel around the pointer (down to 2 seconds), moves with Shift+wheel, and shows the whole track again on double-click; the times under it follow the visible stretch.
- The waveform draws the average loudness (RMS) inside the peaks, so loud, compressed songs still show their shape.
- Reset in the trim panel removes the track's cut at once, so its scissors and time turn back to normal.
- When the list is too long, the status card offers "Trim silence": it cuts the silence at both ends of every track that wasn't trimmed by hand and reports the time saved.
- Click the Track, Artist or Time header to sort the list by that column; click again to reverse. Text sorts in the order of the current language.

### Fixed
- Scrolling the list no longer draws track titles over the column headers.
- While preparing and burning, the progress bar no longer covers the second line of the status card; the card is a little taller.
- The result of a burn ("Done. The disc matches your files." or the problem) stays in the status card after the tray opens, until the list changes or the next burn starts.

## [0.1.0] - 2026-12-10

First public release.

### Added
- In-app download of cdrecord into `%LOCALAPPDATA%\Platter\tools`, checked against a pinned SHA-256 checksum.
- FLAC is decoded by Windows (Media Foundation), bit for bit for 16-bit files, so the flac tool is no longer needed to burn.
- Version information in `Platter.exe`; a release workflow that builds, tests and publishes on a `v*` tag.

- Windows window: drop a music folder or click to choose one; Turkish and English interface.
- Folder check: reads FLAC and WAV headers, flags files that are not 44.1 kHz / 16-bit stereo, unreadable files, and albums that are too long for a CD.
- Track titles and artists from FLAC tags (file name as fallback); album title and artist.
- CD-Text cleaning so titles are safe for the disc.
- CD drive list and blank-disc check (CD-R/CD-RW, free minutes).
- `tools/get-tools.ps1` fetches the helper programs with pinned checksums.
- `tests/run-tests.ps1` with synthetic audio.
- Project documents: README (English, Turkish), contributing guide, code of conduct, security policy, agent instructions (`AGENTS.md`), issue and pull request templates, CI build.

- Burning: decodes FLAC (or rewrites WAV) to plain WAV files, builds a gapless cue sheet with CD-Text, asks once for confirmation, burns in disc-at-once mode at 10x, shows progress, ejects the disc, and keeps the computer awake meanwhile.
- `--dry-run` command-line switch: runs every step with the laser off.
- Closing the window while burning asks for confirmation; the drive is not touched by other checks during a burn.

- Options panel: write speed, gap between tracks, language, CD-Text on/off, verify after burning, test run first, eject when done. Choices are saved in `%APPDATA%\Platter\settings.ini`.
- Verification: reads the burned disc back sector by sector, finds the drive's read offset, and compares it with the source files.
- Optional 2-second gaps between tracks (cue sheet `PREGAP`).

- Track list: drop folders or single files from anywhere and every drop adds to the list; drag to reorder, remove, rename tracks; Sort A-Z; Clear list; "+ Add files" dialog.
- Editable disc name and artist (written as CD-Text), filled in from the tags or the folder name.
- File names like `Artist - Title` are split into artist and title when a file has no tags.
- Space-left bar and time under the list; it turns red when the list doesn't fit.
- A CD's 99-track limit is checked.

- More formats: MP3, M4A/AAC, ALAC, WMA and OGG/Opus through Windows Media Foundation; AIFF; WAV and FLAC at any common rate, bit depth and channel count. Everything is converted to 44.1 kHz/16-bit stereo (windowed-sinc resampling, TPDF dither; CD-quality files pass bit for bit). Tags of MP3/M4A/WMA come from Windows.
- `tools/build.ps1` and `tests/run-tests.ps1` take `-OutDir` to build elsewhere while Platter is running.

- Every track has its own editable artist; the disc artist field is now called "Disc artist".
- The track list is drawn by Platter itself: dragged rows float and the others slide out of the way; dropped files open a gap where they will land; Tab moves between title and artist while editing.
- Dark appearance, following the Windows setting at first; dark title bar on Windows 10 20H1 and later.
- Options open in a column on the right; each setting has an ⓘ icon (and a tooltip on its name) explaining what it does.
- Renamed options: "Disc write speed", "Pause between tracks" (0 to 5 seconds), "App language" (English or Türkçe; Türkçe by default on a Turkish Windows, English otherwise).
- The space-left line is one sentence: "18 tracks, 81:29 minutes in total, 1:33 minutes over the limit" or "... 1:33 minutes of space left".

### Changed
- The disc artist field is gone: each track has its own artist, and the disc-wide artist is worked out automatically.

### Not yet
- Linux.
