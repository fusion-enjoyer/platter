<p align="center"><img src="assets/logo.png" alt="Platter logo" width="128"></p>

# Platter

**English** · [Türkçe](README.tr.md)

Platter is a small, single-purpose tool for burning an album folder to an audio CD. Drop a folder of music (FLAC, WAV, AIFF, MP3, M4A/AAC, ALAC, WMA, OGG/Opus) on the window, pick your drive, press **Burn**. The result is a standard audio CD that plays in any CD player, with track titles stored as CD-Text where the player supports it.

> **Status:** version 0.2.2 for Windows 10 and 11, a single file with everything it needs. It has burned real discs that read back bit-identical to their source files. Linux is planned.

## Download

Get `Platter.exe` from the [latest release](https://github.com/fusion-enjoyer/platter/releases/latest) and double-click it; there is no installer and nothing else to download. The program that writes the disc (`cdrecord`) is inside `Platter.exe`; on first use Platter unpacks it to `%LOCALAPPDATA%\Platter`.

Platter isn't code-signed, so Windows may say it is from an unknown publisher: choose **More info → Run anyway**. Each release also has a `Platter.exe.sha256` file to check the download against.

<p align="center">
  <img src="docs/screenshots/en-ready.png" alt="Platter with an album loaded" width="320">
  <img src="docs/screenshots/en-options.png" alt="Platter in dark mode with the options panel open" width="440">
</p>

## Using it

1. Drop music on the window: a whole album folder, or single files from anywhere. Every drop adds to the list.
2. Arrange the list: drag a row and the others slide out of its way (or use Alt+Up/Down), click × or press Delete to remove, double-click a title or an artist (or F2) to edit it and Tab to jump to the next field, **Sort A-Z** to order by file name, or click the Track, Artist or Time header to sort by that column (click again to reverse).
3. Check the disc name at the top; it is filled in from the tags or the folder name and written to the disc as CD-Text. Every track has its own artist, so a mix can name each one; the disc-wide artist is worked out for you (the shared artist, or "Various Artists"). File names like `Artist - Title.wav` are split into artist and title.
4. Insert a blank CD-R. The bar under the list shows how much of the disc the list will fill and turns red if it doesn't fit. Then **Trim silence** in the status card cuts the silence at the start and end of every track, which is often enough to make it fit.
5. To shorten one track, click its scissors: drag the orange handles on the waveform (scroll to zoom in for detail, Shift+scroll to move, double-click to see the whole track; or type the start and end), listen to the start and end, let **Find silence** place the handles, and add a 2-second fade-out if you cut in the middle of the music. Your files are never changed; only the audio written to the disc is cut.

   <p align="center"><img src="docs/screenshots/en-trim.png" alt="The trim panel with the waveform of the first track, its start and end handles and a fade-out" width="560"></p>

6. Press **Burn** and confirm. Platter prepares the tracks, burns the disc, reads it back to check it, and opens the tray.

Nothing is written before you confirm, and the confirmation says exactly what will be burned where. Closing the window while it works stops the burn too: during a test run the disc stays blank, during the real burn the disc is lost.

## Burn history

Every disc you burn is remembered. The clock button next to **Burn** (or **Ctrl+H**) lists the burned discs with their name, date and time, newest first; click one to see its tracks in the order they were burned, with their artists and lengths, and whether the disc was verified. **Load this list again** puts the same files back in the list with the titles, artists and cuts they were burned with (files that were moved or deleted are left out and counted), so a disc can be burned again. **Remove from history** forgets one disc. The history is kept in `%APPDATA%\Platter\history.txt`; test runs are not recorded.

## Options

Click the gear button next to **Burn**; the options open in a column on the right. Hover a setting or its ⓘ icon to see what it does. **F1** (or the shortcuts button at the bottom of the options and of the trim panel, or the keyboard icon in the trim panel header) lists every keyboard and mouse shortcut. Your choices are remembered in `%APPDATA%\Platter\settings.ini`.

| Option | Values | Default | What it does |
|---|---|---|---|
| Disc write speed | Automatic, 4x, 8x, 10x, 16x, 24x | 10x | Slower burns are kinder to older players. |
| Pause between tracks | 0 to 5 seconds | 0 seconds | 0 keeps live albums and mixes seamless. |
| App language | English, Türkçe | Türkçe on a Turkish Windows, otherwise English | Platter's own buttons and messages. |
| Track titles (CD-Text) | On, Off | On | Writes album and track names for players that show them. |
| Verify after burning | On, Off | On | Reads the whole disc back and compares it with your files (a few minutes). |
| Test run first | On, Off | Off | Rehearses the burn with the laser off before the real one; a failed rehearsal leaves the disc blank, a good one asks whether to burn now. |
| Then burn without asking | On, Off | Off | Only with a test run: starts the real burn right after a good rehearsal instead of asking, for when you won't be at the computer. |
| Eject when done | On, Off | On | Opens the tray at the end. |
| Appearance | Light, Dark | As Windows is set | Light or dark colours. |

`Platter.exe "path\to\album" --dry-run` rehearses everything with the laser off and writes nothing.

## Formats

| Format | Read by | Notes |
|---|---|---|
| FLAC, WAV, AIFF | Platter itself; FLAC is decoded by Windows (bit for bit) | Any common sample rate, 8 to 32-bit, mono to 7.1 |
| MP3, M4A/AAC, ALAC, WMA | Windows (Media Foundation) | Built into Windows 10 and 11. Windows "N" editions need Microsoft's Media Feature Pack |
| OGG Vorbis, Opus | Windows, if "Web Media Extensions" from the Microsoft Store is installed | Otherwise Platter says it can't read the file |

Everything is converted to CD audio (44.1 kHz, 16-bit, stereo) before burning. A CD made from MP3 or M4A sounds like the MP3 or M4A, not better.

## How it works

1. Platter finds the music files in the folder and sorts them by name (2 before 10).
2. It reads title and artist from the tags, falling back to the file name.
3. It checks that every file can be read and that the album fits on the disc.
4. It asks the drive whether the inserted disc is a blank CD-R and how much space it has.
5. After one confirmation it decodes the files and converts them to CD audio (44.1 kHz, 16-bit, stereo: resampled with a windowed-sinc filter, dithered when reduced to 16 bits; CD-quality files are copied bit for bit), writes a cue sheet with CD-Text, and burns the disc in disc-at-once mode, which finalizes it so it plays everywhere.
6. With verification on, it reads every audio sector back, works out the drive's read offset, and compares the disc with the files byte by byte.

Burning is done by `cdrecord` from Jörg Schilling's [cdrtools](https://sourceforge.net/projects/schilytools/), built from its source, plus two small fixes (`tools/cdrecord-patches`: commands to the drive on 64-bit Windows, and gapless track starts that some CD players skipped), by this project's GitHub Actions (`tools/build-cdrecord.sh`, in Cygwin) and carried inside `Platter.exe` together with the Cygwin DLL it runs on. cdrecord is under the CDDL and Cygwin under the LGPL; each release has a `cdrecord-source.zip` with the exact source of both, the patches, their licences and the build script. To use another build of cdrecord, set the `PLATTER_TOOLS` environment variable to its folder. FLAC and the compressed formats are decoded by Windows itself.

An audio CD holds minutes, not megabytes: the player needs uncompressed audio at a fixed rate (about 176 KB per second), so an 80-minute CD-R holds 80 minutes however small your files are.

## Not yet

Planned: Linux. See the roadmap in [AGENTS.md](AGENTS.md).

## Build and test (Windows)

No SDK needed; the C# compiler that ships with Windows is enough.

```
powershell -File tools\get-tools.ps1
powershell -File tools\build.ps1
powershell -File tests\run-tests.ps1
```

- `get-tools.ps1` downloads `flac` (used only by the tests to make FLAC files) and a ready-made `cdrecord` into `tools\bin` for development.
- `build.ps1` produces `dist\Platter.exe`. When `tools\cdrecord` holds the files built by `tools/build-cdrecord.sh` (or the `cdrecord-windows` artifact of a CI run), they are embedded; otherwise the build finds cdrecord in `tools\bin`.
- `run-tests.ps1` builds and runs the tests with synthetic audio; it never touches your drive.

## Layout

```
src/Core/       logic without a user interface (shared with the future Linux version)
src/Windows/    Windows user interface, drive access, burning
assets/         logo
docs/           screenshots, release notes
tools/          build and helper scripts
tests/          test script
```

## About this project

Platter was written entirely with Claude, an AI assistant. The author wanted one simple tool for burning an album to a CD and did not want to deal with large, messy, aging burning suites, so this exists instead.

It is published as is. You are free to use it, change it and fork it however you like, under the MIT license. The author is not interested in debates about AI-written code; if you want it done differently, fork it.

Contributions are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md). AI coding agents should start with [AGENTS.md](AGENTS.md). Security reports: [SECURITY.md](SECURITY.md). Changes: [CHANGELOG.md](CHANGELOG.md).

## Legal note

Use Platter only with music you own or are otherwise allowed to copy.

## License

[MIT](LICENSE)
