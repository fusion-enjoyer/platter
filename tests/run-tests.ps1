# Builds Platter and checks the Core logic with synthetic audio. Nothing is written outside the temp folder.
# FLAC tag tests need tools\bin\flac.exe (run tools\get-tools.ps1 first); they are skipped without it.
# Usage: powershell -File tests\run-tests.ps1      Exit code 0 = all passed.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
& (Join-Path $root 'tools\build.ps1') | Out-Host
[void][Reflection.Assembly]::LoadFrom((Join-Path $root 'dist\Platter.exe'))

$script:failed = 0
$script:passed = 0
function Check([string]$name, $actual, $expected) {
    if ("$actual" -ceq "$expected") { $script:passed++ }
    else { $script:failed++; Write-Host "FAIL  $name`n      expected: [$expected]`n      actual:   [$actual]" -ForegroundColor Red }
}

function New-Wav([string]$path, [int]$rate, [double]$seconds, [double]$freq) {
    $n = [int]($rate * $seconds); $data = New-Object byte[] ($n * 4)
    for ($i = 0; $i -lt $n; $i++) {
        $b = [BitConverter]::GetBytes([int16](8000 * [math]::Sin(2 * [math]::PI * $freq * $i / $rate)))
        $data[4 * $i] = $b[0]; $data[4 * $i + 1] = $b[1]; $data[4 * $i + 2] = $b[0]; $data[4 * $i + 3] = $b[1]
    }
    $ms = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ms
    $w.Write([Text.Encoding]::ASCII.GetBytes('RIFF')); $w.Write([int](36 + $data.Length)); $w.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt '))
    $w.Write([int]16); $w.Write([int16]1); $w.Write([int16]2); $w.Write([int]$rate); $w.Write([int]($rate * 4)); $w.Write([int16]4); $w.Write([int16]16)
    $w.Write([Text.Encoding]::ASCII.GetBytes('data')); $w.Write([int]$data.Length); $w.Write($data); $w.Flush()
    [IO.File]::WriteAllBytes($path, $ms.ToArray())
}

$tmp = Join-Path ([IO.Path]::GetTempPath()) ('platter-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $tmp | Out-Null
try {
    # --- natural sort
    $names = [string[]]@('10 b.wav', '2 a.wav', '1 c.wav', 'A.wav')
    [Array]::Sort($names, (New-Object Platter.Core.NaturalComparer))
    Check 'natural sort' ($names -join '|') '1 c.wav|2 a.wav|10 b.wav|A.wav'

    # --- titles from file names
    Check 'title: dotted number' ([Platter.Core.AlbumScanner]::TitleFromFileName('01. Moon Over The Castle.flac')) 'Moon Over The Castle'
    Check 'title: dash number' ([Platter.Core.AlbumScanner]::TitleFromFileName('07 - Drive You Crazy.wav')) 'Drive You Crazy'
    Check 'title: only digits' ([Platter.Core.AlbumScanner]::TitleFromFileName('1984.wav')) '1984'

    # --- CD-Text cleaning
    Check 'cdtext: turkish' ([Platter.Core.CdText]::Clean([string]::Concat([char]0xC7, 'a', [char]0x0131, [char]0x015F, 'kan ', [char]0x015E, 'ark', [char]0x0131))) 'Caiskan Sarki'
    Check 'cdtext: quotes' ([Platter.Core.CdText]::Clean('THE "BAD"')) "THE 'BAD'"
    Check 'cdtext: cjk' ([Platter.Core.CdText]::Clean([string]::Concat([char]0x65E5, [char]0x672C))) '??'
    Check 'cdtext: length' ([Platter.Core.CdText]::Clean('x' * 200)).Length 80
    Check 'cdtext: empty' ([Platter.Core.CdText]::Clean($null)) ''

    # --- scanning plain WAV files and bad files
    $wavs = Join-Path $tmp 'wavs'; New-Item -ItemType Directory $wavs | Out-Null
    New-Wav "$wavs\10 b.wav" 44100 3 300; New-Wav "$wavs\2 a.wav" 48000 3 300; New-Wav "$wavs\1 c.wav" 44100 3 300
    Set-Content "$wavs\notes.txt" 'x'; Set-Content "$wavs\broken.flac" 'not audio'
    $a = [Platter.Core.AlbumScanner]::Scan($wavs)
    Check 'scan: track count (txt ignored)' $a.Tracks.Count 4
    Check 'scan: order' (($a.Tracks | ForEach-Object FileName) -join '|') '1 c.wav|2 a.wav|10 b.wav|broken.flac'
    Check 'scan: sectors of 3 s at 44.1 kHz' $a.Tracks[0].Sectors 225
    Check 'scan: 48 kHz is wrong format' $a.WrongFormat.Count 1
    Check 'scan: broken file unreadable' $a.Unreadable.Count 1
    Check 'scan: not ready' $a.Ready $false
    Check 'scan: album title falls back to folder' $a.Title 'wavs'
    Check 'scan: title from file name' $a.Tracks[0].Title 'c'

    # --- FLAC tags
    $flac = Join-Path $root 'tools\bin\flac.exe'
    if (Test-Path $flac) {
        function Invoke-Flac {
            $text = & $flac @args 2>&1 | Out-String
            if ($LASTEXITCODE -ne 0) { throw "flac failed with exit code $LASTEXITCODE`: $text" }
        }
        $album = Join-Path $tmp 'tagged'; New-Item -ItemType Directory $album | Out-Null
        New-Wav "$tmp\a.wav" 44100 4 220; New-Wav "$tmp\b.wav" 44100 4 330
        Invoke-Flac -s -f --tag="TITLE=Caf$([char]0xE9) Song" --tag='artist=First Artist' --tag='ALBUM=Test Album' --tag='ALBUMARTIST=The Label' -o "$album\01 a.flac" "$tmp\a.wav"
        Invoke-Flac -s -f --tag='Artist=Second Artist' -o "$album\02 Plain Name.flac" "$tmp\b.wav"
        $t = [Platter.Core.AlbumScanner]::Scan($album)
        Check 'flac: ready' $t.Ready $true
        Check 'flac: title tag' $t.Tracks[0].Title "Caf$([char]0xE9) Song"
        Check 'flac: artist tag (any key case)' $t.Tracks[0].Artist 'First Artist'
        Check 'flac: no title tag -> file name' $t.Tracks[1].Title 'Plain Name'
        Check 'flac: album tag' $t.Title 'Test Album'
        Check 'flac: albumartist tag' $t.Artist 'The Label'
        Check 'flac: 44.1/16/2' $t.Tracks[0].CdFormat $true
        Check 'flac: sectors' $t.Tracks[0].Sectors 300

        Remove-Item "$album\01 a.flac"
        Invoke-Flac -s -f --tag='Artist=First Artist' -o "$album\01 a.flac" "$tmp\a.wav"
        Check 'flac: different artists -> Various Artists' ([Platter.Core.AlbumScanner]::Scan($album)).Artist 'Various Artists'
    }
    else { Write-Host 'SKIP  FLAC tag tests (tools\bin\flac.exe not found)' -ForegroundColor Yellow }

    # --- cdrecord output
    $blank = "Mounted media class:      CD`nMounted media type:       CD-R`ndisk status:              empty`nsession status:           empty`nRemaining writable size:   359844`n"
    $s = [Platter.Core.CdrecordOutput]::ParseMinfo($blank)
    Check 'minfo: blank kind' $s.Kind 'Blank'
    Check 'minfo: blank type' $s.MediaType 'CD-R'
    Check 'minfo: blank sectors' $s.FreeSectors 359844
    Check 'minfo: blank minutes' $s.FreeMinutes 80
    $complete = $blank -replace 'empty', 'complete'
    $dvd = $blank -replace 'class:      CD', 'class:      DVD'
    Check 'minfo: complete disc' ([Platter.Core.CdrecordOutput]::ParseMinfo($complete)).Kind 'NotBlank'
    Check 'minfo: dvd' ([Platter.Core.CdrecordOutput]::ParseMinfo($dvd)).Kind 'NotCd'
    Check 'minfo: no media' ([Platter.Core.CdrecordOutput]::ParseMinfo("Device type    : Removable CD-ROM`n")).Kind 'NoDisc'
    Check 'minfo: cannot open' ([Platter.Core.CdrecordOutput]::ParseMinfo('x: Cannot open or use SCSI driver.')).Kind 'Error'

    $scan = "scsibus0:`n`t0,0,0`t  0) 'ASUS    ' 'SDRW-08V1M-U    ' 'B101' Removable CD-ROM`n`t0,1,0`t  1) *`n`t0,2,0`t  2) 'HL-DT-ST' 'DVDRAM GH24NSD1' 'LG00' Removable CD-ROM`n"
    $entries = [Platter.Core.CdrecordOutput]::ParseScanbus($scan)
    Check 'scanbus: entries' $entries.Count 2
    Check 'scanbus: address' $entries[0].Address '0,0,0'
    Check 'scanbus: model' $entries[0].Model 'SDRW-08V1M-U'
    Check 'scanbus: match by name' ([Platter.Core.CdrecordOutput]::Match($entries, 'HL-DT-ST DVDRAM GH24NSD1 ATA Device')).Address '0,2,0'
    Check 'scanbus: no match' ([Platter.Core.CdrecordOutput]::Match($entries, 'Unknown drive')) $null
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "$script:passed passed, $script:failed failed"
if ($script:failed -gt 0) { exit 1 }
