# Changelog

All notable changes are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/). Platter has no release yet.

## [Unreleased]

### Added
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

### Not yet
- Choosing the disc name, dropping single files, reordering tracks, a space-left bar, MP3/M4A input, Linux.
