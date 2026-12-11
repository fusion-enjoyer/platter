# Builds dist\Platter.exe with the C# compiler that ships with Windows (.NET Framework 4).
# When tools\cdrecord holds cdrecord.exe and cygwin1.dll (built from source by tools/build-cdrecord.sh; CI downloads
# them from its cdrecord job), they are gzipped and embedded, so Platter.exe is the only file users need.
# Usage: powershell -File tools\build.ps1 [-OutDir folder]   (default: dist)
param([string]$OutDir)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw 'C# compiler not found. .NET Framework 4 is required.' }

$out = if ($OutDir) { $OutDir } else { Join-Path $root 'dist' }
New-Item -ItemType Directory -Force $out | Out-Null
$sources = Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object FullName

# cdrecord to embed, if there is one. Platter.Windows.BundledTools.Files names the same three files.
$resources = @()
$cdr = Join-Path $root 'tools\cdrecord'
$gzDir = Join-Path ([IO.Path]::GetTempPath()) ('platter-res-' + [guid]::NewGuid().ToString('N'))
$embed = 'cygwin1.dll', 'cdrecord.exe', 'BUILD-INFO.txt'
if (Test-Path (Join-Path $cdr 'cdrecord.exe')) {
    New-Item -ItemType Directory -Force $gzDir | Out-Null
    foreach ($n in $embed) {
        $src = Join-Path $cdr $n
        if (-not (Test-Path $src)) { throw "$n is missing from $cdr." }
        $gz = Join-Path $gzDir "$n.gz"
        $reader = [IO.File]::OpenRead($src); $writer = [IO.File]::Create($gz)
        $zip = New-Object IO.Compression.GZipStream($writer, [IO.Compression.CompressionMode]::Compress)
        $reader.CopyTo($zip); $zip.Close(); $reader.Close()
        $resources += "/resource:$gz,$n.gz"
    }
    'Embedding cdrecord from ' + $cdr
}
else {
    'Note: tools\cdrecord\cdrecord.exe not found, so this build carries no cdrecord (it will look in tools\bin).'
}

& $csc /nologo /target:winexe /optimize+ `
    /out:"$out\Platter.exe" `
    /win32icon:"$root\assets\platter.ico" `
    /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Management.dll `
    $resources $sources
$code = $LASTEXITCODE
Remove-Item $gzDir -Recurse -Force -ErrorAction SilentlyContinue
if ($code -ne 0) { throw 'Build failed.' }
"Built $out\Platter.exe ($([math]::Round((Get-Item "$out\Platter.exe").Length / 1KB)) KB)"
