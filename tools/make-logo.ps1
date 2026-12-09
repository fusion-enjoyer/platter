# Renders assets/logo.svg's design to assets/logo.png and assets/platter.ico.
# Usage: powershell -File tools\make-logo.ps1
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$assets = Join-Path $root 'assets'

function New-Logo([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $k = $size / 256.0
    function Circle($g, $cx, $cy, $r, $brush, $pen) {
        $rect = New-Object System.Drawing.RectangleF(($cx - $r), ($cy - $r), (2 * $r), (2 * $r))
        if ($brush) { $g.FillEllipse($brush, $rect) }
        if ($pen) { $g.DrawEllipse($pen, $rect) }
    }
    $disc = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#2a2c31'))
    $amber = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#e8a23a'))
    $groove = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#3b3e45')), ([single][math]::Max(1, 2 * $k))
    $shine = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(46, 255, 255, 255)), ([single][math]::Max(1, 6 * $k))
    $shine.StartCap = 'Round'; $shine.EndCap = 'Round'
    $c = 128 * $k
    Circle $g $c $c (120 * $k) $disc $null
    Circle $g $c $c (92 * $k) $null $groove
    Circle $g $c $c (66 * $k) $null $groove
    Circle $g $c $c (44 * $k) $amber $null
    Circle $g $c $c (12 * $k) $disc $null
    $arc = New-Object System.Drawing.RectangleF((8 * $k), (8 * $k), (240 * $k), (240 * $k))
    $g.DrawArc($shine, $arc, -90, 90)
    $g.Dispose()
    return $bmp
}

(New-Logo 512).Save((Join-Path $assets 'logo.png'), [System.Drawing.Imaging.ImageFormat]::Png)

# multi-size ICO with PNG-compressed frames
$sizes = 16, 32, 48, 64, 128, 256
$frames = foreach ($s in $sizes) {
    $ms = New-Object System.IO.MemoryStream
    (New-Logo $s).Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    , $ms.ToArray()
}
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$frames[$i].Length); $w.Write([uint32]$offset)
    $offset += $frames[$i].Length
}
foreach ($f in $frames) { $w.Write($f) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $assets 'platter.ico'), $out.ToArray())
'assets/logo.png and assets/platter.ico written'
