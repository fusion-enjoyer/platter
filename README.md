<p align="center"><img src="assets/logo.png" alt="Platter logo" width="128"></p>

# Platter

**English** · [Türkçe](README.tr.md)

Platter is a small, single-purpose tool for burning an album folder to an audio CD. Drop a folder of FLAC or WAV files on the window, pick your drive, press **Burn**. The result is a standard audio CD that plays in any player, with track titles stored as CD-Text where the player supports it.

> **Status:** early development. The first Windows version is being built; Linux is planned afterwards. Nothing here is a release yet.

## Goals

- One window, one button. No project files, no wizards.
- Small and portable: no installer, no background services.
- Plays everywhere: standard Red Book audio CD, finalized.
- Honest checks before burning: format, total length, blank disc.
- Optional read-back verification after burning.

## Planned options

| Option | Values | Default |
|---|---|---|
| Write speed | Auto / 4x / 8x / 10x / 16x | 10x |
| Track titles (CD-Text) | On / Off | On |
| Verify after burning | On / Off | On |
| Test run first (laser off) | On / Off | Off |
| Gap between tracks | None / 2 s | None |
| Eject when done | On / Off | On |
| Language | English / Türkçe | System language |

## How it will work

1. Platter finds the audio files in the folder and sorts them by name.
2. It reads title and artist from the tags, falling back to file names.
3. It checks that every file is 44.1 kHz / 16-bit stereo and that the total fits on the disc.
4. It checks that the inserted disc is a blank CD-R.
5. After one confirmation it decodes the files, burns the disc in disc-at-once mode and finalizes it.

Burning is done by [cdrtools](https://cdrtools.sourceforge.net/)' `cdrecord`, and FLAC decoding by the [Xiph FLAC](https://xiph.org/flac/) tools. Neither is bundled in this repository; a script in `tools/` will fetch them from their official sources.

## Build and test (Windows)

No SDK needed; the C# compiler that ships with Windows is enough.

```
powershell -File tools\get-tools.ps1
powershell -File tools\build.ps1
powershell -File tests\run-tests.ps1
```

- `get-tools.ps1` downloads `flac` and `cdrecord` from their official sources into `tools\bin` and checks their SHA-256 checksums.
- `build.ps1` produces `dist\Platter.exe` (about 50 KB).
- `run-tests.ps1` builds and runs the tests with synthetic audio; it never touches your drive.

Platter can load a folder, read titles and artists, check the tracks, list your CD drives, tell whether the disc in the drive is blank, and burn the album with track titles. The options panel is not built yet.

To rehearse without writing anything, run `dist\Platter.exe "path\to\album" --dry-run`: it goes through every step with the laser off and leaves the disc blank.

## Layout

```
src/Core/       logic without a user interface
src/Windows/    Windows user interface
assets/         logo
docs/           documentation and screenshots
tools/          helper scripts
```

## About this project

Platter was written entirely with Claude, an AI assistant. The author wanted one simple tool for burning an album to a CD and did not want to deal with large, messy, aging burning suites, so this exists instead.

It is published as is. You are free to use it, change it and fork it however you like, under the MIT license. The author is not interested in debates about AI-written code; if you want it done differently, fork it.

Contributions are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md). AI coding agents should start with [AGENTS.md](AGENTS.md). Security reports: [SECURITY.md](SECURITY.md). Changes: [CHANGELOG.md](CHANGELOG.md).

## Legal note

Use Platter only with music you own or are otherwise allowed to copy.

## License

[MIT](LICENSE)
