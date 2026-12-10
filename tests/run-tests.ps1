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

    # --- artist and title from file names
    function Split-Name([string]$n) { $ar = ''; $ti = ''; [Platter.Core.AlbumScanner]::SplitFileName($n, [ref]$ar, [ref]$ti); "$ar|$ti" }
    Check 'split: artist - title' (Split-Name 'Duman - Ah.m4a') 'Duman|Ah'
    Check 'split: number, artist - title' (Split-Name '03. Duman - Bal.flac') 'Duman|Bal'
    Check 'split: number - title' (Split-Name '07 - Drive You Crazy.wav') '|Drive You Crazy'
    Check 'split: hyphen inside a word' (Split-Name 'Hyphen-ated Name.wav') '|Hyphen-ated Name'

    # --- building a list from several places
    $dir1 = Join-Path $tmp 'list1'; $dir2 = Join-Path $tmp 'list2'
    New-Item -ItemType Directory $dir1, $dir2 | Out-Null
    New-Wav "$dir1\Duman - Ah.wav" 44100 2 300; New-Wav "$dir1\Duman - Bal.wav" 44100 2 330; New-Wav "$dir2\Other - Song.wav" 44100 2 360
    Set-Content "$dir1\x.txt" 'x'
    $al = New-Object Platter.Core.Album
    Check 'list: add folder' ($al.Add([Platter.Core.AlbumScanner]::ScanPaths([string[]]@($dir1)))) 2
    Check 'list: artist from file names' $al.Artist 'Duman'
    Check 'list: title from file name' $al.Tracks[0].Title 'Ah'
    Check 'list: disc name from folder' $al.Title 'list1'
    Check 'list: insert single file at 1' ($al.Add([Platter.Core.AlbumScanner]::ScanPaths([string[]]@("$dir2\Other - Song.wav")), 1)) 1
    Check 'list: order after insert' (($al.Tracks | ForEach-Object Title) -join '|') 'Ah|Song|Bal'
    Check 'list: mixed artists' $al.Artist 'Various Artists'
    Check 'list: duplicates skipped' ($al.Add([Platter.Core.AlbumScanner]::ScanPaths([string[]]@($dir1)))) 0
    $al.Move(0, 2)
    Check 'list: move first to last' (($al.Tracks | ForEach-Object Title) -join '|') 'Song|Bal|Ah'
    $al.Remove(1)
    Check 'list: remove' (($al.Tracks | ForEach-Object Title) -join '|') 'Song|Ah'
    $al.SortByName()
    Check 'list: sort by file name' (($al.Tracks | ForEach-Object Title) -join '|') 'Ah|Song'
    $al.Title = 'My Mix'
    Check 'list: chosen disc name' "$($al.Title) $($al.TitleChosen) default=$($al.DefaultTitle)" 'My Mix True default=list1'
    Check 'list: chosen name goes into the cue sheet' (([Platter.Core.CueSheet]::Build($al, $true)) -match 'TITLE "My Mix"') $true
    $al.Clear()
    Check 'list: clear' "$($al.Tracks.Count) [$($al.Title)] $($al.TitleChosen)" '0 [] False'
    Check 'list: folder plus file, other files ignored' ([Platter.Core.AlbumScanner]::ScanPaths([string[]]@($dir2, "$dir1\Duman - Bal.wav", "$dir1\x.txt"))).Count 2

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

        # cue sheet with CD-Text
        $expectedCue = "PERFORMER `"The Label`"`nTITLE `"Test Album`"`n" +
            "FILE `"01.wav`" WAVE`n  TRACK 01 AUDIO`n    TITLE `"Cafe Song`"`n    PERFORMER `"First Artist`"`n    INDEX 01 00:00:00`n" +
            "FILE `"02.wav`" WAVE`n  TRACK 02 AUDIO`n    TITLE `"Plain Name`"`n    PERFORMER `"Second Artist`"`n    INDEX 01 00:00:00`n"
        Check 'cue: with CD-Text' ([Platter.Core.CueSheet]::Build($t, $true)) $expectedCue
        $plainCue = [Platter.Core.CueSheet]::Build($t, $false)
        Check 'cue: without CD-Text has no titles' ($plainCue -match 'TITLE|PERFORMER') $false
        Check 'cue: wav names' ([Platter.Core.CueSheet]::WavName(9)) '10.wav'
        $gapCue2 = [Platter.Core.CueSheet]::Build($t, $false, 2)
        Check 'cue: 2 s pregap before track 2 only' (([regex]::Matches($gapCue2, 'PREGAP 00:02:00')).Count) 1
        Check 'cue: pregap sits between TRACK 02 and its INDEX' ($gapCue2 -match "TRACK 02 AUDIO`n    PREGAP 00:02:00`n    INDEX 01 00:00:00") $true

        # preparing the files for cdrecord (needs flac)
        $env:PLATTER_TOOLS = Join-Path $root 'tools\bin'
        $work = Join-Path $tmp 'work'; New-Item -ItemType Directory $work | Out-Null
        $opt = New-Object Platter.Windows.BurnOptions
        $log = New-Object Text.StringBuilder
        $report = [Action[Platter.Windows.BurnProgress]] { param($p) }
        $problem = [Platter.Windows.Burner]::Prepare($t, $work, $opt, $report, $log)
        Check 'prepare: no problem' $problem $null
        Check 'prepare: 01.wav size (44-byte header + samples)' (Get-Item "$work\01.wav").Length (44 + 176400 * 4)
        Check 'prepare: 02.wav exists' (Test-Path "$work\02.wav") $true
        Check 'prepare: cue written' ([IO.File]::ReadAllText("$work\album.cue")) $expectedCue
        $head = [IO.File]::ReadAllBytes("$work\01.wav")[0..43]
        Check 'prepare: wav header' ([Text.Encoding]::ASCII.GetString($head, 0, 4) + [Text.Encoding]::ASCII.GetString($head, 8, 8)) 'RIFFWAVEfmt '

        Remove-Item "$album\01 a.flac"
        Invoke-Flac -s -f --tag='Artist=First Artist' -o "$album\01 a.flac" "$tmp\a.wav"
        Check 'flac: different artists -> Various Artists' ([Platter.Core.AlbumScanner]::Scan($album)).Artist 'Various Artists'
    }
    else { Write-Host 'SKIP  FLAC tag tests (tools\bin\flac.exe not found)' -ForegroundColor Yellow }

    # --- WAV with an extra chunk before the data is rewritten as a plain WAV
    $odd = Join-Path $tmp 'oddwav'; New-Item -ItemType Directory $odd | Out-Null
    $pcm = New-Object byte[] (44100 * 4); for ($i = 0; $i -lt $pcm.Length; $i++) { $pcm[$i] = [byte](($i * 7) % 251) }
    $ms = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ms
    $w.Write([Text.Encoding]::ASCII.GetBytes('RIFF')); $w.Write([int](4 + 24 + 12 + 8 + $pcm.Length)); $w.Write([Text.Encoding]::ASCII.GetBytes('WAVE'))
    $w.Write([Text.Encoding]::ASCII.GetBytes('fmt ')); $w.Write([int]16); $w.Write([int16]1); $w.Write([int16]2); $w.Write([int]44100); $w.Write([int]176400); $w.Write([int16]4); $w.Write([int16]16)
    $w.Write([Text.Encoding]::ASCII.GetBytes('LIST')); $w.Write([int]4); $w.Write([Text.Encoding]::ASCII.GetBytes('abcd'))
    $w.Write([Text.Encoding]::ASCII.GetBytes('data')); $w.Write([int]$pcm.Length); $w.Write($pcm); $w.Flush()
    [IO.File]::WriteAllBytes("$odd\1 odd.wav", $ms.ToArray())
    $oa = [Platter.Core.AlbumScanner]::Scan($odd)
    Check 'odd wav: readable, cd format' ($oa.Tracks[0].CdFormat) $true
    Check 'odd wav: samples' $oa.Tracks[0].Samples 44100
    $oddWork = Join-Path $tmp 'oddwork'; New-Item -ItemType Directory $oddWork | Out-Null
    $opt2 = New-Object Platter.Windows.BurnOptions
    $rep2 = [Action[Platter.Windows.BurnProgress]] { param($p) }
    Check 'odd wav: prepare ok' ([Platter.Windows.Burner]::Prepare($oa, $oddWork, $opt2, $rep2, (New-Object Text.StringBuilder))) $null
    $outBytes = [IO.File]::ReadAllBytes("$oddWork\01.wav")
    Check 'odd wav: output length' $outBytes.Length (44 + $pcm.Length)
    Check 'odd wav: audio data identical' ([BitConverter]::ToString($outBytes[44..($outBytes.Length - 1)]) -ceq [BitConverter]::ToString($pcm)) $true

    # --- cdrecord progress and arguments
    $p1 = [Platter.Core.CdrecordOutput]::ParseProgress('Track 01:   12 of   31 MB written (fifo 100%) [buf  97%]  24.0x.')
    Check 'progress: kind' $p1.Kind 'Track'
    Check 'progress: track' $p1.Track 1
    Check 'progress: done/total' "$($p1.MbDone)/$($p1.MbTotal)" '12/31'
    Check 'progress: fixating' ([Platter.Core.CdrecordOutput]::ParseProgress('Fixating...')).Kind 'Fixating'
    Check 'progress: other line' ([Platter.Core.CdrecordOutput]::ParseProgress('Starting new track at sector: 13478')).Kind 'None'
    $o = New-Object Platter.Windows.BurnOptions
    Check 'args: defaults (verify on, so Platter ejects later)' ([Platter.Windows.Burner]::BuildArguments('0,0,0', $o)) 'dev=0,0,0 speed=10 -v -dao -audio -pad -text cuefile=album.cue'
    $o.Verify = $false
    Check 'args: no verify -> cdrecord ejects' ([Platter.Windows.Burner]::BuildArguments('0,0,0', $o)) 'dev=0,0,0 speed=10 -v -dao -audio -pad -text -eject cuefile=album.cue'
    Check 'args: laser-off pass never ejects' ([Platter.Windows.Burner]::BuildArguments('0,0,0', $o, $true)) 'dev=0,0,0 speed=10 -v -dao -audio -pad -dummy -text cuefile=album.cue'
    $o.Speed = 0
    Check 'args: automatic speed' ([Platter.Windows.Burner]::BuildArguments('0,0,0', $o)) 'dev=0,0,0 -v -dao -audio -pad -text -eject cuefile=album.cue'
    $o.Dummy = $true; $o.CdText = $false; $o.Eject = $false; $o.Speed = 4
    Check 'args: dummy, no text, no eject' ([Platter.Windows.Burner]::BuildArguments('0,1,0', $o)) 'dev=0,1,0 speed=4 -v -dao -audio -pad -dummy cuefile=album.cue'

    # --- read-back verification against a simulated disc
    $refA = "$oddWork\01.wav"
    New-Wav "$tmp\b2.wav" 44100 2 440
    $b2 = [Platter.Core.AlbumScanner]::Scan($tmp).Tracks | Where-Object FileName -eq 'b2.wav'
    $refB = "$tmp\ref-b.wav"
    [Platter.Core.WavFile]::WriteCanonical($b2.Path, $b2.DataOffset, $b2.Samples, $refB)
    $S = 2352
    function New-Disc([int[]]$starts, [int]$offsetSamples) {
        $files = @($refA, $refB)
        $total = $starts[1] * $S + [math]::Ceiling(((Get-Item $refB).Length - 44) / $S) * $S
        $ref = New-Object byte[] ($total + 2 * $S)
        for ($i = 0; $i -lt 2; $i++) {
            $data = [IO.File]::ReadAllBytes($files[$i])
            [Array]::Copy($data, 44, $ref, $starts[$i] * $S, $data.Length - 44)
        }
        $disc = New-Object byte[] $ref.Length
        $shift = $offsetSamples * 4
        for ($i = 0; $i -lt $disc.Length; $i++) { $j = $i + $shift; if ($j -ge 0 -and $j -lt $ref.Length) { $disc[$i] = $ref[$j] } }
        , $disc
    }
    function Invoke-Verify([byte[]]$disc, [int[]]$starts, [int[]]$badLbas) {
        $script:vDisc = $disc; $script:vBad = $badLbas
        $reader = [Platter.Core.SectorReader] {
            param($lba, $count, $buf)
            foreach ($b in $script:vBad) { if ($b -ge $lba -and $b -lt $lba + $count) { return $false } }
            if (($lba + $count) * 2352 -gt $script:vDisc.Length) { return $false }
            [Array]::Copy($script:vDisc, $lba * 2352, $buf, 0, $count * 2352); return $true
        }
        [Platter.Core.Verifier]::Verify($reader, $starts, [string[]]@($refA, $refB), $null)
    }
    $gapless = [int[]]@(0, 75)
    $v = Invoke-Verify (New-Disc $gapless 0) $gapless @()
    Check 'verify: identical disc' "$($v.Ok) $($v.Different) $($v.Unreadable) offset=$($v.ReadOffset) found=$($v.OffsetFound)" 'True 0 0 offset=0 found=True'
    $v = Invoke-Verify (New-Disc $gapless 37) $gapless @()
    Check 'verify: drive with +37 sample offset' "$($v.Ok) offset=$($v.ReadOffset)" 'True offset=37'
    $v = Invoke-Verify (New-Disc $gapless -12) $gapless @()
    Check 'verify: drive with -12 sample offset' "$($v.Ok) offset=$($v.ReadOffset)" 'True offset=-12'
    $gapped = [int[]]@(0, 225)
    $v = Invoke-Verify (New-Disc $gapped 0) $gapped @()
    Check 'verify: 2 s gap between tracks' $v.Ok $true
    $bad = New-Disc $gapless 0; $bad[10 * $S + 99] = $bad[10 * $S + 99] -bxor 0xFF
    $v = Invoke-Verify $bad $gapless @()
    Check 'verify: one changed byte' "$($v.Ok) different=$($v.Different) track1=$($v.Tracks[0].Different)" 'False different=1 track1=1'
    $v = Invoke-Verify (New-Disc $gapless 0) $gapless @(100)
    Check 'verify: unreadable sector' "$($v.Ok) $([bool]($v.Unreadable -gt 0)) track2=$([bool]($v.Tracks[1].Unreadable -gt 0))" 'False True track2=True'

    # --- cue sheet with gaps
    $gapCue = [Platter.Core.CueSheet]::Build($oa, $false, 2)
    Check 'cue: single track has no pregap' ($gapCue -match 'PREGAP') $false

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
