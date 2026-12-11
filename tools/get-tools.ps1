# Fetches the two helper programs Platter uses into tools\bin (not committed to the repository):
#   flac.exe, metaflac.exe   from the official Xiph FLAC release on GitHub
#   cdrecord.exe + cygwin1.dll   from the InfraRecorder installer on SourceForge (it bundles cdrtools); only a
#                                development fallback: releases embed cdrecord built from source (tools/build-cdrecord.sh)
# Every download is checked against a pinned SHA-256 before it is used.
# Usage: powershell -File tools\get-tools.ps1
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$root = Split-Path $PSScriptRoot -Parent
$bin = Join-Path $root 'tools\bin'
$work = Join-Path ([IO.Path]::GetTempPath()) ('platter-tools-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $bin, $work | Out-Null

$flacUrl = 'https://github.com/xiph/flac/releases/download/1.5.0/flac-1.5.0-win.zip'
$flacSha = '53f1500f0d6e7c61379d7fee50d4a9f7f504c650009506d9ba015530d76c0dde'
$irUrl = 'https://sourceforge.net/projects/infrarecorder/files/InfraRecorder/0.53/ir053_x64.msi/download'
$irSha = '332704763605252ef9e88d2a8ce6d076719f0acb307db231069483ae5ca407ff'

function Get-Verified([string]$url, [string]$sha, [string]$file) {
    Write-Host "Downloading $url"
    # curl.exe ships with Windows 10 and later; SourceForge answers Invoke-WebRequest with an HTML page instead of the file.
    $curl = Get-Command curl.exe -ErrorAction SilentlyContinue
    if ($curl) {
        $ok = $false
        foreach ($try in 1..3) {
            & $curl.Source --silent --show-error --location --fail --output $file $url
            if ($LASTEXITCODE -eq 0) { $ok = $true; break }
            Write-Host "Attempt $try failed, retrying..."
            Start-Sleep -Seconds (3 * $try)
        }
        if (-not $ok) { throw "Download failed for $url" }
    }
    else {
        Invoke-WebRequest -Uri $url -OutFile $file -UseBasicParsing
    }
    $actual = (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $sha) { throw "Checksum mismatch for $url (got $actual). Nothing was installed." }
}

try {
    # FLAC
    $zip = Join-Path $work 'flac.zip'
    Get-Verified $flacUrl $flacSha $zip
    Expand-Archive $zip -DestinationPath (Join-Path $work 'flac') -Force
    foreach ($n in 'flac.exe', 'metaflac.exe', 'libFLAC.dll') {
        $f = Get-ChildItem (Join-Path $work 'flac') -Recurse -Filter $n | Where-Object FullName -match 'Win64' | Select-Object -First 1
        if (-not $f) { throw "$n not found in the FLAC archive." }
        Copy-Item $f.FullName $bin -Force
    }

    # cdrecord (administrative extract: nothing gets installed on the system)
    $msi = Join-Path $work 'ir.msi'
    Get-Verified $irUrl $irSha $msi
    $target = Join-Path $work 'ir'
    $p = Start-Process msiexec.exe -ArgumentList '/a', "`"$msi`"", '/qn', "TARGETDIR=`"$target`"" -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "Could not unpack the InfraRecorder installer (msiexec exit code $($p.ExitCode))." }
    foreach ($n in 'cdrecord.exe', 'cygwin1.dll') {
        $f = Get-ChildItem $target -Recurse -Filter $n | Select-Object -First 1
        if (-not $f) { throw "$n not found in the InfraRecorder installer." }
        Copy-Item $f.FullName $bin -Force
    }
    $lic = Get-ChildItem $target -Recurse -Filter COPYING | Select-Object -First 1
    if ($lic) { Copy-Item $lic.FullName (Join-Path $bin 'COPYING.cdrtools.txt') -Force }

    Write-Host ''
    Get-ChildItem $bin | ForEach-Object { '{0,-24} {1,8} KB' -f $_.Name, [math]::Round($_.Length / 1KB) }
    Write-Host "Tools are in $bin"
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
