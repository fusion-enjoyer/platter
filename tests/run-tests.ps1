# Builds Platter and checks the Core logic with synthetic audio. Nothing is written outside the temp folder.
# FLAC tag tests need tools\bin\flac.exe (run tools\get-tools.ps1 first); they are skipped without it.
# Usage: powershell -File tests\run-tests.ps1 [-OutDir folder]      Exit code 0 = all passed.
# -OutDir builds somewhere else, for when dist\Platter.exe is open and locked.
param([string]$OutDir)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $OutDir) { $OutDir = Join-Path $root 'dist' }
& (Join-Path $root 'tools\build.ps1') -OutDir $OutDir | Out-Host
[void][Reflection.Assembly]::LoadFrom((Join-Path $OutDir 'Platter.exe'))
[Platter.Windows.MfAudio]::Register()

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
    Check 'scan: 48 kHz is accepted, to be converted' "$($a.WrongFormat.Count) $($a.Tracks[1].Supported) $($a.Tracks[1].CdFormat)" '0 True False'
    Check 'scan: broken file unreadable' $a.Unreadable.Count 1
    Check 'scan: not ready' $a.Ready $false
    Check 'scan: album title falls back to folder' $a.Title 'wavs'
    Check 'scan: title from file name' $a.Tracks[0].Title 'c'

    # --- artist and title from file names
    function Split-Name([string]$n) { $ar = ''; $ti = ''; [Platter.Core.AlbumScanner]::SplitFileName($n, [ref]$ar, [ref]$ti); "$ar|$ti" }
    Check 'split: artist - title' (Split-Name 'Band - Ah.m4a') 'Band|Ah'
    Check 'split: number, artist - title' (Split-Name '03. Band - Bal.flac') 'Band|Bal'
    Check 'split: number - title' (Split-Name '07 - Drive You Crazy.wav') '|Drive You Crazy'
    Check 'split: hyphen inside a word' (Split-Name 'Hyphen-ated Name.wav') '|Hyphen-ated Name'

    # --- building a list from several places
    $dir1 = Join-Path $tmp 'list1'; $dir2 = Join-Path $tmp 'list2'
    New-Item -ItemType Directory $dir1, $dir2 | Out-Null
    New-Wav "$dir1\Band - Ah.wav" 44100 2 300; New-Wav "$dir1\Band - Bal.wav" 44100 2 330; New-Wav "$dir2\Other - Song.wav" 44100 2 360
    Set-Content "$dir1\x.txt" 'x'
    $al = New-Object Platter.Core.Album
    Check 'list: add folder' ($al.Add([Platter.Core.AlbumScanner]::ScanPaths([string[]]@($dir1)))) 2
    Check 'list: artist from file names' $al.Artist 'Band'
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
    $al.SortBy('title', $true)
    Check 'list: sort by title, descending' (($al.Tracks | ForEach-Object Title) -join '|') 'Song|Ah'
    $al.SortBy('artist', $false)
    Check 'list: sort by artist' (($al.Tracks | ForEach-Object Artist) -join '|') 'Band|Other'
    $al.SortBy('time', $true)
    Check 'list: sort by time keeps equal lengths in place' (($al.Tracks | ForEach-Object Title) -join '|') 'Ah|Song'
    $tr = New-Object Platter.Core.Album
    foreach ($n in @('Zeytin', [string]::Concat([char]0xD6, 'yle'), 'Opera', 'yle')) { $x = New-Object Platter.Core.TrackInfo; $x.Title = $n; $x.Path = $n; [void]$tr.Add([Platter.Core.TrackInfo[]]@($x)) }
    $culture = [Threading.Thread]::CurrentThread.CurrentCulture
    [Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::GetCultureInfo('tr-TR')
    $tr.SortBy('title', $false)
    [Threading.Thread]::CurrentThread.CurrentCulture = $culture
    Check 'list: Turkish letters sort in Turkish order' (($tr.Tracks | ForEach-Object Title) -join '|') ([string]::Concat('Opera|', [char]0xD6, 'yle|yle|Zeytin'))
    $al.Title = 'My Mix'
    Check 'list: chosen disc name' "$($al.Title) $($al.TitleChosen) default=$($al.DefaultTitle)" 'My Mix True default=list1'
    Check 'list: chosen name goes into the cue sheet' (([Platter.Core.CueSheet]::Build($al, $true)) -match 'TITLE "My Mix"') $true
    $al.Clear()
    Check 'list: clear' "$($al.Tracks.Count) [$($al.Title)] $($al.TitleChosen)" '0 [] False'
    Check 'list: folder plus file, other files ignored' ([Platter.Core.AlbumScanner]::ScanPaths([string[]]@($dir2, "$dir1\Band - Bal.wav", "$dir1\x.txt"))).Count 2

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
        # FLAC now goes through Windows' decoder; at 16 bits it must come out bit for bit
        $srcBytes = [IO.File]::ReadAllBytes("$tmp\a.wav"); $outBytes = [IO.File]::ReadAllBytes("$work\01.wav")
        $same = $srcBytes.Length -eq $outBytes.Length
        for ($i = 44; $same -and $i -lt $srcBytes.Length; $i += 997) { if ($srcBytes[$i] -ne $outBytes[$i]) { $same = $false } }
        Check 'prepare: FLAC decoded bit for bit (sampled every 997 bytes)' $same $true
        Check 'prepare: FLAC went through Windows, not the flac tool' ($log.ToString() -match 'flac tool') $false
        Check 'prepare: FLAC decoded bit for bit (full hash)' ([BitConverter]::ToString((New-Object Security.Cryptography.SHA256Managed).ComputeHash($outBytes, 44, $outBytes.Length - 44))) ([BitConverter]::ToString((New-Object Security.Cryptography.SHA256Managed).ComputeHash($srcBytes, 44, $srcBytes.Length - 44)))
        Check 'prepare: cue written' ([IO.File]::ReadAllText("$work\album.cue")) $expectedCue
        $head = [IO.File]::ReadAllBytes("$work\01.wav")[0..43]
        Check 'prepare: wav header' ([Text.Encoding]::ASCII.GetString($head, 0, 4) + [Text.Encoding]::ASCII.GetString($head, 8, 8)) 'RIFFWAVEfmt '

        Remove-Item "$album\01 a.flac"
        Invoke-Flac -s -f --tag='Artist=First Artist' -o "$album\01 a.flac" "$tmp\a.wav"
        Check 'flac: different artists -> Various Artists' ([Platter.Core.AlbumScanner]::Scan($album)).Artist 'Various Artists'
    }
    else { Write-Host 'SKIP  FLAC tag tests (tools\bin\flac.exe not found)' -ForegroundColor Yellow }

    # --- converting other formats to CD audio
    Add-Type -TypeDefinition @'
using System; using System.IO; using System.Text;
public static class TestAudio {
    // A sine tone; bits 8/16/24/32 integer, or 32 float when isFloat. Little-endian WAV, or big-endian AIFF when aiff.
    public static void Write(string path, int rate, int channels, int bits, bool isFloat, bool aiff, double seconds, double freq) {
        int frames = (int)(rate * seconds), size = bits / 8;
        byte[] data = new byte[frames * channels * size];
        for (int f = 0; f < frames; f++) {
            double s = 0.25 * Math.Sin(2 * Math.PI * freq * f / rate);
            for (int c = 0; c < channels; c++) {
                int at = (f * channels + c) * size;
                if (isFloat) { byte[] b = BitConverter.GetBytes((float)s); if (aiff) Array.Reverse(b); Array.Copy(b, 0, data, at, 4); continue; }
                long v = (long)Math.Round(s * (1L << (bits - 1)));
                for (int i = 0; i < size; i++) data[at + (aiff ? size - 1 - i : i)] = (byte)(v >> (8 * i));
                if (bits == 8 && !aiff) data[at] = (byte)(v + 128);
            }
        }
        using (var w = new BinaryWriter(File.Create(path))) {
            if (!aiff) {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)(isFloat ? 3 : 1)); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * size);
                w.Write((short)(channels * size)); w.Write((short)bits); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
            } else {
                w.Write(Encoding.ASCII.GetBytes("FORM")); BE(w, 4 + 26 + 16 + data.Length); w.Write(Encoding.ASCII.GetBytes("AIFF"));
                w.Write(Encoding.ASCII.GetBytes("COMM")); BE(w, 18); BE16(w, channels); BE(w, frames); BE16(w, bits); w.Write(Extended(rate));
                w.Write(Encoding.ASCII.GetBytes("SSND")); BE(w, 8 + data.Length); BE(w, 0); BE(w, 0); w.Write(data);
            }
        }
    }
    static void BE(BinaryWriter w, int v) { w.Write(new byte[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }); }
    static void BE16(BinaryWriter w, int v) { w.Write(new byte[] { (byte)(v >> 8), (byte)v }); }
    static byte[] Extended(int rate) {
        int exp = 16383 + 63; ulong m = (ulong)rate;
        while ((m & 0x8000000000000000UL) == 0) { m <<= 1; exp--; }
        byte[] b = new byte[10]; b[0] = (byte)(exp >> 8); b[1] = (byte)exp;
        for (int i = 0; i < 8; i++) b[2 + i] = (byte)(m >> (56 - 8 * i));
        return b;
    }
    // Samples of a plain 44-byte-header 16-bit stereo WAV.
    public static short[] Read16(string path) {
        byte[] b = File.ReadAllBytes(path); short[] s = new short[(b.Length - 44) / 2];
        for (int i = 0; i < s.Length; i++) s[i] = (short)(b[44 + 2 * i] | (b[45 + 2 * i] << 8));
        return s;
    }
    // Sign changes with hysteresis, so low-level noise (silence at the start of an AAC file) is not counted.
    public static int ZeroCrossings(short[] s, int channel) {
        const int t = 1000; int n = 0, side = 0;
        for (int i = channel; i < s.Length; i += 2) {
            int now = s[i] > t ? 1 : s[i] < -t ? -1 : 0;
            if (now != 0 && side != 0 && now != side) n++;
            if (now != 0) side = now;
        }
        return n;
    }
    public static int Peak(short[] s) { int p = 0; foreach (short v in s) p = Math.Max(p, Math.Abs((int)v)); return p; }
    public static int MaxDiff(short[] a, short[] b) { int m = 0; for (int i = 0; i < Math.Min(a.Length, b.Length); i++) m = Math.Max(m, Math.Abs(a[i] - b[i])); return m; }
    public static bool LeftEqualsRight(short[] s) { for (int i = 0; i + 1 < s.Length; i += 2) if (s[i] != s[i + 1]) return false; return true; }
    // silence, then a tone, then silence, as a plain CD WAV
    public static void WriteGap(string path, double lead, double tone, double tail) {
        int a = (int)(44100 * lead), b = (int)(44100 * tone), c = (int)(44100 * tail), n = a + b + c;
        byte[] data = new byte[n * 4];
        for (int f = a; f < a + b; f++) { short v = (short)(8000 * Math.Sin(2 * Math.PI * 1000 * f / 44100)); data[4*f] = (byte)v; data[4*f+1] = (byte)(v >> 8); data[4*f+2] = (byte)v; data[4*f+3] = (byte)(v >> 8); }
        using (var w = new BinaryWriter(File.Create(path))) {
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(44100); w.Write(176400); w.Write((short)4); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
        }
    }
}
'@
    $conv = Join-Path $tmp 'convert'; New-Item -ItemType Directory $conv | Out-Null
    function Convert-One([string]$name) {
        $album1 = New-Object Platter.Core.Album
        [void]$album1.Add([Platter.Core.AlbumScanner]::ScanPaths([string[]]@("$conv\$name")))
        $out = Join-Path $conv ($name + '-out'); New-Item -ItemType Directory -Force $out | Out-Null
        $problem = [Platter.Windows.Burner]::Prepare($album1, $out, (New-Object Platter.Windows.BurnOptions), ([Action[Platter.Windows.BurnProgress]] { param($p) }), (New-Object Text.StringBuilder))
        if ($problem) { return $null }
        , [TestAudio]::Read16("$out\01.wav")
    }
    # reference: the same 1 kHz tone written directly as CD audio
    [TestAudio]::Write("$conv\ref.wav", 44100, 2, 16, $false, $false, 2, 1000)
    $ref = [TestAudio]::Read16("$conv\ref.wav")

    [TestAudio]::Write("$conv\r48.wav", 48000, 2, 16, $false, $false, 2, 1000)
    $o = Convert-One 'r48.wav'
    Check '48 kHz: length becomes 2 s at 44.1 kHz' ($o.Length / 2) 88200
    $zc = [TestAudio]::ZeroCrossings($o, 0)
    Check '48 kHz: 1 kHz tone keeps its pitch' ([bool]($zc -ge 3990 -and $zc -le 4010)) $true
    $pk = [TestAudio]::Peak($o)
    Check '48 kHz: level kept' ([bool]($pk -ge 7900 -and $pk -le 8500)) $true

    [TestAudio]::Write("$conv\r96.wav", 96000, 2, 24, $false, $false, 2, 1000)
    $o = Convert-One 'r96.wav'
    Check '96 kHz/24-bit: length' ($o.Length / 2) 88200
    $zc = [TestAudio]::ZeroCrossings($o, 1)
    Check '96 kHz/24-bit: pitch' ([bool]($zc -ge 3990 -and $zc -le 4010)) $true

    [TestAudio]::Write("$conv\mono.wav", 44100, 1, 16, $false, $false, 2, 1000)
    $o = Convert-One 'mono.wav'
    Check 'mono: copied to both sides, bit for bit' "$([TestAudio]::LeftEqualsRight($o)) $([TestAudio]::MaxDiff($o, $ref))" 'True 0'

    [TestAudio]::Write("$conv\b24.wav", 44100, 2, 24, $false, $false, 2, 1000)
    $o = Convert-One 'b24.wav'
    Check '24-bit: reduced to 16-bit within the dither' ([bool]([TestAudio]::MaxDiff($o, $ref) -le 2)) $true

    [TestAudio]::Write("$conv\fl.wav", 44100, 2, 32, $true, $false, 2, 1000)
    $o = Convert-One 'fl.wav'
    Check 'float WAV: converted within the dither' ([bool]([TestAudio]::MaxDiff($o, $ref) -le 2)) $true

    [TestAudio]::Write("$conv\big.aiff", 44100, 2, 16, $false, $true, 2, 1000)
    $o = Convert-One 'big.aiff'
    Check 'AIFF 16-bit: bit for bit' ([TestAudio]::MaxDiff($o, $ref)) 0

    [TestAudio]::Write("$conv\r22.aiff", 22050, 1, 8, $false, $true, 2, 500)
    $o = Convert-One 'r22.aiff'
    Check 'AIFF 22 kHz mono 8-bit: length' ($o.Length / 2) 88200

    # --- trimming
    [TestAudio]::WriteGap("$conv\gap.wav", 2, 3, 4)
    $wf = [Platter.Core.Waveform]::FromCdWav("$conv\gap.wav")
    Check 'waveform: length' $wf.Frames (9 * 44100)
    Check 'waveform: 10 ms blocks' $wf.Peaks.Length 900
    $s = [long]0; $e = [long]0
    [Platter.Core.Trim]::FindSilence($wf, [ref]$s, [ref]$e)
    Check 'silence: start (2 s, minus a 0.05 s margin)' $s (2 * 44100 - 2205)
    Check 'silence: end (4 s, minus a 0.5 s margin)' $e (4 * 44100 - 22050)
    $quiet = New-Object Platter.Core.Waveform; $quiet.Frames = 44100; $quiet.Peaks = New-Object float[] 100
    [Platter.Core.Trim]::FindSilence($quiet, [ref]$s, [ref]$e)
    Check 'silence: an all-silent track is left alone' "$s $e" '0 0'

    Copy-Item "$conv\gap.wav" "$conv\cut.wav"
    [Platter.Core.Trim]::Apply("$conv\cut.wav", 44100, 88200, $false)
    $orig = [TestAudio]::Read16("$conv\gap.wav"); $cut = [TestAudio]::Read16("$conv\cut.wav")
    Check 'trim: length' ($cut.Length / 2) (9 * 44100 - 44100 - 88200)
    Check 'trim: kept audio unchanged' "$($cut[2 * 44100]) $($cut[2 * 44100 + 1])" "$($orig[2 * 88200]) $($orig[2 * 88200 + 1])"
    [TestAudio]::WriteGap("$conv\fade.wav", 0, 5, 0)
    [Platter.Core.Trim]::Apply("$conv\fade.wav", 0, 0, $true)
    $fd = [TestAudio]::Read16("$conv\fade.wav")
    $tailPeak = 0; for ($i = $fd.Length - 200; $i -lt $fd.Length; $i++) { $tailPeak = [math]::Max($tailPeak, [math]::Abs([int]$fd[$i])) }
    $midPeak = 0; for ($i = 2 * 44100 * 2; $i -lt 2 * 44100 * 2 + 200; $i++) { $midPeak = [math]::Max($midPeak, [math]::Abs([int]$fd[$i])) }
    Check 'fade: ends near silence' ([bool]($tailPeak -lt 50)) $true
    Check 'fade: before the last 2 s untouched' ([bool]($midPeak -gt 7900)) $true
    $refused = $false
    try { [Platter.Core.Trim]::Apply("$conv\fade.wav", 44100 * 3, 44100 * 3, $false) } catch { $refused = $true }
    Check 'trim: nothing left is refused' $refused $true

    # the burn preparation applies a track's trim
    $ta = New-Object Platter.Core.Album
    [void]$ta.Add([Platter.Core.AlbumScanner]::ScanPaths([string[]]@("$conv\gap.wav")))
    $ta.Tracks[0].TrimStart = 44100; $ta.Tracks[0].TrimEnd = 3 * 44100
    $tw = Join-Path $conv 'trim-out'; New-Item -ItemType Directory $tw | Out-Null
    Check 'prepare: trimmed track ok' ([Platter.Windows.Burner]::Prepare($ta, $tw, (New-Object Platter.Windows.BurnOptions), ([Action[Platter.Windows.BurnProgress]] { param($p) }), (New-Object Text.StringBuilder))) $null
    Check 'prepare: trimmed length on disc' (((Get-Item "$tw\01.wav").Length - 44) / 4) (5 * 44100)
    Check 'prepare: album length counts the trim' $ta.TotalSectors (5 * 75)

    $tt = New-Object Platter.Core.TrackInfo; $tt.SampleRate = 44100; $tt.Samples = 44100 * 60; $tt.TrimStart = 44100; $tt.TrimEnd = 44100 * 9
    Check 'trim: track length on disc' "$($tt.Seconds) $($tt.Sectors) $($tt.Trimmed)" '50 3750 True'
    Check 'time: format' ([Platter.Core.Trim]::Format([long](44100 * 261.4))) '4:21.4'
    $p = [long]0
    Check 'time: parse m:ss.t' "$([Platter.Core.Trim]::TryParse('4:21.4', [ref]$p)) $p" "True $([long][math]::Round(261.4 * 44100))"
    Check 'time: parse seconds with a comma' "$([Platter.Core.Trim]::TryParse('12,5', [ref]$p)) $p" 'True 551250'
    Check 'time: reject nonsense' ([Platter.Core.Trim]::TryParse('1:75', [ref]$p)) $false

    # compressed formats through Media Foundation: make an M4A from the reference tone with Windows' own encoder
    $m4a = "$conv\tone.m4a"
    $made = $false
    try {
        Add-Type -AssemblyName System.Runtime.WindowsRuntime
        $null = [Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
        $null = [Windows.Media.Transcoding.MediaTranscoder, Windows.Media.Transcoding, ContentType = WindowsRuntime]
        $null = [Windows.Media.MediaProperties.MediaEncodingProfile, Windows.Media.MediaProperties, ContentType = WindowsRuntime]
        $methods = [System.WindowsRuntimeSystemExtensions].GetMethods()
        $opTask = $methods | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
        $progTask = $methods | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncActionWithProgress`1' } | Select-Object -First 1
        function Wait-Op($op, [Type]$type) { $t = $opTask.MakeGenericMethod($type).Invoke($null, @($op)); $t.Wait(-1) | Out-Null; $t.Result }
        $srcFile = Wait-Op ([Windows.Storage.StorageFile]::GetFileFromPathAsync("$conv\ref.wav")) ([Windows.Storage.StorageFile])
        $folder = Wait-Op ([Windows.Storage.StorageFolder]::GetFolderFromPathAsync($conv)) ([Windows.Storage.StorageFolder])
        $dstFile = Wait-Op ($folder.CreateFileAsync('tone.m4a', [Windows.Storage.CreationCollisionOption]::ReplaceExisting)) ([Windows.Storage.StorageFile])
        $profile = [Windows.Media.MediaProperties.MediaEncodingProfile]::CreateM4a([Windows.Media.MediaProperties.AudioEncodingQuality]::Medium)
        $prep = Wait-Op ((New-Object Windows.Media.Transcoding.MediaTranscoder).PrepareFileTranscodeAsync($srcFile, $dstFile, $profile)) ([Windows.Media.Transcoding.PrepareTranscodeResult])
        if ($prep.CanTranscode) { $t = $progTask.MakeGenericMethod([double]).Invoke($null, @($prep.TranscodeAsync())); $t.Wait(-1) | Out-Null; $made = (Test-Path $m4a) -and (Get-Item $m4a).Length -gt 0 }
    }
    catch { $made = $false }
    if ($made -and [Platter.Windows.MfAudio]::Start()) {
        $mt = [Platter.Core.AlbumScanner]::ScanFile($m4a)
        Check 'm4a: read by Media Foundation' "$($mt.Readable) $($mt.Container) $($mt.SampleRate) $($mt.Channels)" 'True external 44100 2'
        Check 'm4a: length about 2 s' ([bool]([math]::Abs($mt.Samples - 88200) -lt 4410)) $true
        $o = Convert-One 'tone.m4a'
        Check 'm4a: decoded' ([bool]($o -ne $null -and $o.Length -gt 0)) $true
        if ($o) {
            $zc = [TestAudio]::ZeroCrossings($o, 0)
            Check "m4a: 1 kHz tone survives AAC (crossings $zc)" ([bool]($zc -ge 3900 -and $zc -le 4100)) $true
        }
    }
    else { Write-Host 'SKIP  M4A tests (Media Foundation or its AAC encoder is not available here)' -ForegroundColor Yellow }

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

    # --- burn history
    $rec = [Platter.Core.BurnRecord]::FromAlbum($a, (New-Object DateTime 2026, 12, 11, 15, 30, 5), 'verified', 2)
    Check 'history: tracks in disc order' (($rec.Tracks | ForEach-Object Title) -join '|') (($a.Tracks | ForEach-Object Title) -join '|')
    Check 'history: disc name' $rec.Title 'wavs'
    $rec.Title = "Road`tTrip"; $rec.Tracks[0].Artist = "Two`nLines"; $rec.Tracks[0].TrimStart = 44100; $rec.Tracks[0].FadeOut = $true
    $recs = New-Object 'System.Collections.Generic.List[Platter.Core.BurnRecord]'; $recs.Add($rec)
    $text = [Platter.Core.BurnHistory]::Format($recs)
    $back = [Platter.Core.BurnHistory]::Parse($text + "disc`tnot a date`tok`t0`tx`ty`ntrack`torphan`t`t1`t0`t0`t0`tp`nsomething new`n")
    Check 'history: one disc read back, bad lines skipped' $back.Count 1
    Check 'history: tabs and line breaks become spaces' "$($back[0].Title)|$($back[0].Tracks[0].Artist)" 'Road Trip|Two Lines'
    Check 'history: date, result and gap' "$($back[0].When.ToString('yyyy-MM-dd HH:mm:ss'))|$($back[0].Result)|$($back[0].GapSeconds)" '2026-12-11 15:30:05|verified|2'
    Check 'history: track details' "$($back[0].Tracks.Count)|$($back[0].Tracks[0].TrimStart)|$($back[0].Tracks[0].FadeOut)|$($back[0].Tracks[0].Path)|$($back[0].Tracks[0].Seconds)" "$($a.Tracks.Count)|44100|True|$($a.Tracks[0].Path)|3"
    $hist = Join-Path $tmp 'history\history.txt'
    Check 'history: missing file is empty' ([Platter.Core.BurnHistory]::Load($hist)).Count 0
    $older = [Platter.Core.BurnRecord]::FromAlbum($a, (New-Object DateTime 2026, 1, 2), 'ok', 0); $older.Title = 'Older'
    [void][Platter.Core.BurnHistory]::Add($hist, $older); [void][Platter.Core.BurnHistory]::Add($hist, $rec)
    Check 'history: newest first' (([Platter.Core.BurnHistory]::Load($hist) | ForEach-Object Title) -join '|') 'Road Trip|Older'

    # --- cdrecord carried inside Platter.exe (only when the build embedded it; CI always does)
    if (Test-Path (Join-Path $root 'tools\cdrecord\cdrecord.exe')) {
        Check 'bundled: embedded' ([Platter.Windows.BundledTools]::Present) $true
        $unpack = Join-Path $tmp 'unpack'
        $folder = [Platter.Windows.BundledTools]::UnpackTo($unpack)
        Check 'bundled: unpacked' ($folder -ne $null) $true
        foreach ($n in [Platter.Windows.BundledTools]::Files) {
            Check "bundled: $n identical" ((Get-FileHash (Join-Path $folder $n)).Hash) ((Get-FileHash (Join-Path $root "tools\cdrecord\$n")).Hash)
        }
        Set-Content (Join-Path $folder 'cygwin1.dll') 'damaged'
        Check 'bundled: unpacking again gives the same folder' ([Platter.Windows.BundledTools]::UnpackTo($unpack)) $folder
        Check 'bundled: a damaged file is replaced' ((Get-FileHash (Join-Path $folder 'cygwin1.dll')).Hash) ((Get-FileHash (Join-Path $root 'tools\cdrecord\cygwin1.dll')).Hash)
        $version = [Platter.Windows.Tools]::Run((Join-Path $folder 'cdrecord.exe'), '-version', 30000)
        Write-Host "bundled cdrecord: $version"
        Check 'bundled: cdrecord runs' ($version -match '^Cdrecord') $true
        Check 'bundled: build info names the source' ([Platter.Windows.BundledTools]::Info() -match 'schily-.*\.tar\.bz2') $true
    }
    else { Write-Host 'Skipped the bundled cdrecord tests: tools\cdrecord is empty.' }
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "$script:passed passed, $script:failed failed"
if ($script:failed -gt 0) { exit 1 }
