# AGENTS.md

Instructions for AI coding agents (and humans in a hurry) working in this repository. Read this first; it is kept short and current. If something here is wrong, fix it in the same change.

## What Platter is

A tiny desktop tool that burns a folder of FLAC/WAV files to a standard audio CD. One window, one button. Windows first, Linux later. MIT licensed. Public docs are bilingual (English and Turkish).

## Status and roadmap

| Step | What | State |
|---|---|---|
| 1 | Window, folder drop, track checks, drive list | done |
| 2 | Tags (title/artist), CD-Text cleaning, blank-disc check | done |
| 3 | Burning: decode, cue sheet with CD-Text, confirmation, progress, eject | done: first real burn (17 tracks, 78 min, CD-Text) read back identical to the source |
| 4 | Options (speed, CD-Text on/off, verify, test run, gap, eject, language), settings file, read-back verification, screenshots | done; gaps (PREGAP) burned on a real disc: 1 s gaps read back as exactly 75 silent sectors |
| 5 | Track list (requested by the maintainer): drop single files or folders and every drop adds to the list, drag to reorder, remove, rename tracks, editable disc name and artist, "Artist - Title" file names split, space-left bar | done; dragging, renaming and the file dialog not yet tried by hand |
| 6 | More input formats (requested by the maintainer): AIFF and float/24-bit/any-rate WAV and FLAC in Core; MP3, M4A/AAC, ALAC, WMA, OGG/Opus through Windows Media Foundation; conversion to 44.1 kHz/16-bit/stereo with resampling and dither | done; tested with synthetic audio and real M4A files |
| - | Track trimming (requested by the maintainer): per-track trim panel with waveform, fade-out; "Trim silence" for the whole list when it does not fit | done; dragging handles and listening not yet tried by hand |
| - | Burn history (requested by the maintainer): every burned disc with name, date and time; its tracks in burn order with artists; load the list again; remove | done; not yet tried by hand |
| 7 | Linux front end over the same Core (plug a decoder such as ffmpeg into `Codecs`) | next |

## Next steps (agreed with the maintainer, in this order)

1. **Real-disc check**: done on 2026-12-11 (19 tracks, 79:55, trimmed and faded tracks, 1 s gaps, test run first, verify on): 0 unreadable sectors, CD-Text album title and all track titles present, every gap 75 silent sectors. The first-run "Download" it mentions no longer exists (cdrecord is embedded, see step 3). Original plan: one blank CD-R (needs the maintainer to insert it and press Burn): a list with trimmed and faded tracks, a 2 s pause between tracks, verify on, test run first on, some M4A sources. Confirm the read-back verification passes and the PREGAP gaps play.
2. **Release v0.2.0**: done on 2026-12-11. Was: everything since 0.1.0 (track list, header sorting, trimming, dark mode, options column, status card, FLAC via Windows, shortcuts). Follow "Releasing" below.
3. **Bundle cdrecord, built from source**: done and released as v0.2.1 on 2026-12-11 (older releases were removed from GitHub at the maintainer's request): `tools/build-cdrecord.sh` builds cdrecord from schilytools 2021-09-18 in Cygwin (`.github/workflows/cdrecord.yml`, cached by the script's hash), `tools/build.ps1` embeds it, `BundledTools` unpacks it, releases attach `cdrecord-source.zip`. Checked on the reference drive: blank CD-R seen, test run, ask-after-test. Not yet tried: closing the window during a test run, and a machine that never had InfraRecorder. v0.2.2 (2026-12-11) adds `02-gapless-cue-index0.patch`; a gapless disc burned with it played through on the maintainer's standalone player.
4. **Linux front end** (roadmap step 7): new UI over `src/Core`; `cdrecord`/`wodim` and ffmpeg from the distribution's packages plugged into `Codecs`; raw sector reading for verification via Linux CD-ROM ioctls.

Later, if ever: code signing (needs a paid certificate) to remove Windows' "unknown publisher" warning.

Also unverified so far: the CI results of the last few pushes were not looked at (the public GitHub API rate limit was hit; read them on the Actions page instead).

## Hard constraints

- **Windows build uses only what ships with Windows.** C# 5 via `csc.exe` from .NET Framework 4 (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`). No SDK, no NuGet, no new runtime dependencies. This means **no C# 6+ syntax**: no `?.`, no `$"..."`, no `nameof`, no expression-bodied members, no `out var`, no auto-property initializers.
- **`src/Core` has no UI and no Windows-only APIs.** It must stay reusable on Linux. Anything that touches WinForms, WMI, drive letters or the registry goes in `src/Windows`.
- **External tools run as separate processes** (`cdrecord`, `flac`). Binaries are never committed. The only bundled one is cdrecord (with `cygwin1.dll`), and only as built by CI from source with that source attached to the release (`cdrecord-source.zip`); keep it that way: no prebuilt binaries from elsewhere inside Platter.exe. For development, `tools/get-tools.ps1` downloads flac and InfraRecorder's cdrecord with pinned SHA-256 checksums into `tools/bin/` (git-ignored).
- **Never burn a disc, and never delete or overwrite user files, unless the user explicitly asked.** Tests must not touch an optical drive. Use `cdrecord -dummy` for rehearsals.
- **No personal data in the repository**: no real names, e-mail addresses, home paths, drive serials or user music. Screenshots must come from synthetic data. Commits use the project's GitHub no-reply identity.

## Commands

```
powershell -File tools\get-tools.ps1     # once: fetch flac + cdrecord into tools\bin
sh tools/build-cdrecord.sh tools/cdrecord-out   # in Cygwin (gcc-core make curl bzip2 xz): cdrecord from source; copy its bin\ to tools\cdrecord
powershell -File tools\build.ps1         # build dist\Platter.exe (embeds tools\cdrecord\* when present)
powershell -File tests\run-tests.ps1     # build + run all tests, exit code 0 = pass
powershell -File tests\run-tests.ps1 -OutDir <folder>   # same, when dist\Platter.exe is open and locked
powershell -File tools\make-logo.ps1     # regenerate assets\logo.png and platter.ico
```

`tests/run-tests.ps1` generates synthetic audio in the temp folder; it needs `tools\bin\flac.exe` only for the FLAC-tag tests (skipped otherwise). Run it before every commit that touches `src/`.

## Layout

```
src/Core/
  Album.cs        Album, TrackInfo, AlbumScanner (folder scan, tags, natural sort, sector math)
  AudioHeader.cs  FLAC/WAV header parsing, no decoding
  FlacTags.cs     Vorbis comments from FLAC, pure C#
  CdText.cs       makes titles safe for CD-Text (ASCII only, 80 chars)
  CueSheet.cs     builds the cue sheet (gapless, optional CD-Text)
  WavFile.cs      rewrites audio as a plain 44-byte-header WAV
  PcmFile.cs      reads samples of uncompressed WAV/AIFF (8-32 bit, float, big-endian) into an IPcmSink
  CdConverter.cs  IPcmSink that writes CD audio: windowed-sinc resampler (Kaiser), mono/surround folding, TPDF dither; 16-bit 44.1 kHz passes bit for bit
  Codecs.cs       hooks the platform fills for formats Core can't read (Probe, Decode, Extensions)
  Verifier.cs     compares a disc with the burned WAVs through a SectorReader delegate; finds the read offset (nearest match to 0)
  Trim.cs         Waveform (10 ms peaks of a CD WAV), silence detection with margins, cutting and the 2 s fade-out, m:ss.t time format
  BurnHistory.cs  BurnRecord (one burned disc and its tracks), history file format (tab-separated text), load/save/add
  Disc.cs         DiscStatus, and parsers for cdrecord -minfo / -scanbus output
src/Windows/
  Program.cs      entry point (DPI aware)
  MainForm.cs     the window; disc checks run on a worker thread
  DropPanel.cs    the drop target shown while the list is empty
  TrackList.cs    the editable track list, drawn by hand: animated drag to reorder, a gap opens for dropped files, title and artist editing (Tab moves on), x or Delete to remove, Alt+Up/Down
  CapacityBar.cs  the sentence and thin bar under the list: how full the disc will be
  Widgets.cs      hand-drawn controls that share one look: Segmented (option choices), Toggle (on/off), Picker (drive), IconButton (gear, close), StatusCard (the single status area with dot, title, detail, progress and an action such as Trim silence)
  InfoIcon.cs     the small circled i next to each option; MainForm.Explain puts the description on it as a tooltip
  Theme.cs        light and dark colour sets, Windows dark-mode detection, dark title bar
  DriveList.cs    optical drives via WMI (letter + model)
  Tools.cs        finds/runs helper tools (also via PLATTER_TOOLS env var), DiscCheck (scanbus + minfo)
  Burner.cs       prepare, optional laser-off test pass, burn, verify, eject; BuildArguments is the single place that defines the command line
  RawCd.cs        read-only drive access: TOC, raw audio sectors, eject (DeviceIoControl)
  TrimPanel.cs    the trim column: WaveView (peaks + RMS waveform, two handles, wheel zoom, Shift+wheel pan), start/end fields, play, find silence, fade, apply; Reset clears the track at once
  ShortcutsWindow.cs  the F1 list of keyboard and mouse shortcuts; add a line there when you add a shortcut
  TrimCache.cs    decoded CD WAVs of tracks opened for trimming (temp folder per session, reused by the burn) and playback of short stretches
  Settings.cs     options saved in %APPDATA%\Platter\settings.ini; HistoryPath (history.txt next to it)
  HistoryWindow.cs  the burn history window (Ctrl+H, clock button next to Burn) and RowList, a scrollable owner-drawn list; MainForm records a burn in FinishBurn and loads a list back in LoadFromHistory
  BundledTools.cs   cdrecord.exe, cygwin1.dll and BUILD-INFO.txt embedded (gzipped) by build.ps1; unpacked to %LOCALAPPDATA%\Platter\cdrecord-<hash> on first use
  AssemblyInfo.cs   version number; keep it equal to the release tag
  MfAudio.cs      Media Foundation source reader (decode to float) and Windows property store (tags); registered into Codecs at startup
  Strings.cs      L.S(english, turkish) language switch; L.Percent for "41%" vs "%41"
tools/            build, build-cdrecord (Cygwin), get-tools, make-logo scripts
tests/            run-tests.ps1
assets/           logo (SVG source, PNG, ICO)
```

## Rehearsing a burn

`Platter.exe <folder> --dry-run` goes through every step including the confirmation, but runs `cdrecord -dummy` (laser off) and does not eject. Use it, with a blank CD-R in the drive, to check burning changes; a rehearsal leaves the disc blank. While the window is busy it must not touch the drive (no disc checks) and closing it asks for confirmation.

## Conventions

- **Every user-visible string goes through `L.S("English", "Türkçe")`.** Add both languages in the same change. Keep sentences short, sentence case, no exclamation marks, no trailing period on labels.
- Colours come from `Theme` (`T` in MainForm), never hard-coded, so both light and dark mode keep working. New option: add it to `Settings`, give it an `InfoIcon` explanation in `ApplyTexts`. Use the controls in `Widgets.cs` instead of WinForms ComboBox/CheckBox so everything looks the same in both themes. Messages go through `discLabel`/`status`/`note` (hidden labels) and show up in the status card via `RefreshCard`.
- **When behaviour users can see changes, update `README.md` and `README.tr.md` together, plus `CHANGELOG.md`.** Keep the two READMEs in sync.
- Parsing of external program output belongs in `Core` as a pure function with a test (see `CdrecordOutput` and its tests), not inline in the UI.
- Long work (anything that runs a tool) must not block the UI thread; marshal results back with `BeginInvoke`.
- Avoid non-ASCII characters in `.ps1` files: Windows PowerShell 5.1 reads BOM-less files as ANSI. Build such strings from `[char]` codes.
- Commit messages: short imperative subject ("Add blank-disc check"), body only when the why is not obvious. One logical change per commit.
- Prefer small, boring code over clever code. No new dependency without a strong reason.

## Facts about the burning tools (verified on real hardware)

These save hours; trust them unless you re-verify.

- `cdrecord -scanbus` lists drives as `bus,target,lun` (for example `0,0,0`). **cdrecord on Windows cannot address a drive by letter.** Map a Windows drive to its address by matching the model name from WMI (`Win32_CDROMDrive.Caption`) against the scanbus entry (`CdrecordOutput.Match`).
- `cdrecord dev=0,0,0 -minfo` reports `Mounted media class`, `Mounted media type`, `disk status` (`empty` for blank) and `Remaining writable size` in sectors (a blank 80-minute CD-R is 359844). With no disc, those fields are absent.
- An audio CD that plays everywhere: `cdrecord dev=0,0,0 speed=10 -dao -audio -pad -text cuefile=album.cue`, run in a folder holding 44.1 kHz/16-bit WAV files named in the cue sheet. Disc-at-once mode finalizes the disc. The cue sheet carries CD-Text:
  ```
  PERFORMER "Album artist"
  TITLE "Album title"
  FILE "01.wav" WAVE
    TRACK 01 AUDIO
      TITLE "Song"
      PERFORMER "Artist"
      INDEX 01 00:00:00
  ```
  One `FILE` per track with `INDEX 01 00:00:00` gives gapless playback. Titles must pass through `CdText.Clean` (no double quotes, ASCII only).
- `cdrecord -dummy` simulates the whole burn with the laser off; use it to validate a cue sheet before spending a disc. It takes about as long as a real burn.
- `flac.exe` needs `libFLAC.dll` in the same folder (`get-tools.ps1` copies it). A machine that happens to have FLAC on its PATH hides this; CI, which is clean, does not. Test tool changes with winget/PATH entries removed.
- FLAC is decoded by Media Foundation like the compressed formats; 16-bit lossless sources (FLAC, ALAC) are requested as 16-bit PCM so they pass bit for bit (a test checks this). The `flac` tool is only a fallback on machines that have it, and the tests use it to create FLAC files.
- Media Foundation: `MFCreateSourceReaderFromURL`, ask for `MFAudioFormat_Float` without setting rate or channels so the decoder keeps the file's own format; `CdConverter` resamples. Duration comes from `MF_PD_DURATION` (100 ns units). It may be missing on Windows N editions and server images; `MfAudio.Start()` reports that and the tests skip the M4A part.
- Tags for MP3/M4A/WMA come from the Windows property system (`System.Title`, `System.Music.Artist`, `System.Music.AlbumTitle`, `System.Music.AlbumArtist`); several artists arrive as a string vector.
- Read-back verification works by raw-reading audio sectors (`IOCTL_CDROM_RAW_READ`, `0x2403E`, track mode 2) and comparing with the decoded audio; on the reference drive the read offset was 0. `cdda2wav` misreports the track count on these discs and `readcd -c2scan` hung, so do not rely on them.
- The bundled cdrecord is `Cdrecord-ProDVD-ProBD-Clone 3.02a10` from schilytools 2021-09-18 (Schilling's last release). Its build: keep only the needed entries in `TARGETS/` (and `TARGETS/__slot`, or nothing is built), run plain `make` (not `-j`: smake rejects GNU make's jobserver flags). `.sh` and `.patch` files must stay LF (`.gitattributes`) or Cygwin bash and patch fail. Build without libintl (preset `ac_cv_lib_intl_gettext=no`) so it needs only cygwin1.dll.
- The 64-bit cdrecord needs `tools/cdrecord-patches/01-spti-x64-length.patch`: unpatched, every SCSI command except INQUIRY fails through SPTI ("retryable error" with GOOD STATUS), so the drive shows as "Generic CD-ROM" and Platter says no disc. Without admin rights cdrecord prints six "Insufficient ... privileges" warnings; they are harmless on Windows.
- `tools/cdrecord-patches/02-gapless-cue-index0.patch`: unpatched 3.02a10 sends an INDEX 00 cue entry at the same address as INDEX 01 for every gapless track. On the reference drive the TOC came out right but every sector from track 2 to the end had Q subchannel "track 02 index 00"; PCs play such a disc (they use the TOC), a Roadstar player skipped all tracks after the first. With PREGAP the entries differ and the disc is fine. To see the cue sheet cdrecord would send, without a drive: link `cdrecord.c` (main renamed) and `drv_mmc.c` (`gen_cue_mmc` made non-static) with a small main that runs parsecue, setleadinout, setpregaps, checktsize, gen_cue_mmc.
- SourceForge answers PowerShell's `Invoke-WebRequest` with an HTML page; use `curl.exe` and verify the checksum (see `tools/get-tools.ps1`).
- Hold the drive open for as short a time as possible: every `cdrecord` call spins it up. Check the disc on window activation and on drive change, not on a timer.

## Releasing

1. Set the version in `src/Windows/AssemblyInfo.cs`, move the `Unreleased` items in `CHANGELOG.md` under the new version, and write `docs/release-notes/vX.Y.Z.md` (English and Turkish).
2. Commit, then push a tag `vX.Y.Z`. `.github/workflows/release.yml` builds cdrecord (or reuses the cached build), builds and tests Platter, and publishes `Platter.exe`, its `.sha256` and `cdrecord-source.zip` with those notes.
3. `Platter.exe` carries cdrecord (CDDL) and cygwin1.dll (LGPL), so `cdrecord-source.zip` (their exact source, licences, build script) must be on every release, and the release notes should say so.

## Out of scope

Erasing discs, copying discs, data CDs, DVD/Blu-ray, cover art, online lookups. Say no to these unless the maintainer changes this file.
