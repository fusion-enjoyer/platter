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

### Not yet
- Burning. The Burn button only validates for now.
