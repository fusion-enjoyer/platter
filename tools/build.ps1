# Builds dist\Platter.exe with the C# compiler that ships with Windows (.NET Framework 4).
# Usage: powershell -File tools\build.ps1 [-OutDir folder]   (default: dist)
param([string]$OutDir)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw 'C# compiler not found. .NET Framework 4 is required.' }

$out = if ($OutDir) { $OutDir } else { Join-Path $root 'dist' }
New-Item -ItemType Directory -Force $out | Out-Null
$sources = Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object FullName

& $csc /nologo /target:winexe /optimize+ `
    /out:"$out\Platter.exe" `
    /win32icon:"$root\assets\platter.ico" `
    /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Management.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll `
    $sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
"Built $out\Platter.exe ($([math]::Round((Get-Item "$out\Platter.exe").Length / 1KB)) KB)"
