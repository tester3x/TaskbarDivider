<#
make-icon.ps1
Regenerates taskbardivider.ico (a clean vertical divider bar) using only
built-in .NET System.Drawing. Writes a PNG-compressed multi-size ICO
(16, 24, 32, 48, 64, 128, 256), which Windows Vista+ fully supports.

Usage:  powershell -ExecutionPolicy Bypass -File .\make-icon.ps1
Output: .\taskbardivider.ico
#>

Add-Type -AssemblyName System.Drawing

function New-DividerPng([int]$size) {
    # supersample 4x for smooth edges at small sizes
    $ss = 4
    $S  = $size * $ss
    $bmp = New-Object System.Drawing.Bitmap($S, $S)
    $g   = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    # hairline vertical divider: ~6% wide (min 1 final px), ~80% tall,
    # centered, rounded ends, flat soft light gray at partial alpha —
    # no box, no fill, no outline, transparent everywhere else
    $barW = [Math]::Max($ss, [int]($S * 0.06))
    $barH = [int]($S * 0.80)
    $x = [int](($S - $barW) / 2)
    $y = [int](($S - $barH) / 2)

    # rounded-rect path (pill)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $barW
    $path.AddArc($x, $y, $d, $d, 180, 90) | Out-Null
    $path.AddArc($x + $barW - $d, $y, $d, $d, 270, 90) | Out-Null
    $path.AddArc($x + $barW - $d, $y + $barH - $d, $d, $d, 0, 90) | Out-Null
    $path.AddArc($x, $y + $barH - $d, $d, $d, 90, 90) | Out-Null
    $path.CloseFigure()

    # #C9C9CF at ~82% alpha: visible on dark taskbars, subtle not bright
    $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(210, 201, 201, 207))
    $g.FillPath($brush, $path)

    $brush.Dispose(); $path.Dispose(); $g.Dispose()

    # downsample to target size
    $final = New-Object System.Drawing.Bitmap($size, $size)
    $g2 = [System.Drawing.Graphics]::FromImage($final)
    $g2.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g2.DrawImage($bmp, 0, 0, $size, $size)
    $g2.Dispose(); $bmp.Dispose()

    # return PNG bytes
    $ms = New-Object System.IO.MemoryStream
    $final.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $final.Dispose()
    return ,$ms.ToArray()
}

$sizes  = 16, 24, 32, 48, 64, 128, 256
$images = foreach ($s in $sizes) { ,(New-DividerPng $s) }

# --- write ICO container (PNG-compressed entries) ---
$out = New-Object System.IO.MemoryStream
$bw  = New-Object System.IO.BinaryWriter($out)

# ICONDIR
$bw.Write([UInt16]0)               # reserved
$bw.Write([UInt16]1)               # type: icon
$bw.Write([UInt16]$sizes.Count)    # image count

$offset = 6 + (16 * $sizes.Count)  # header + directory entries
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $len = $images[$i].Length
    $bw.Write([Byte]($(if ($s -ge 256) { 0 } else { $s })))  # width  (0 = 256)
    $bw.Write([Byte]($(if ($s -ge 256) { 0 } else { $s })))  # height (0 = 256)
    $bw.Write([Byte]0)             # palette
    $bw.Write([Byte]0)             # reserved
    $bw.Write([UInt16]1)           # planes
    $bw.Write([UInt16]32)          # bpp
    $bw.Write([UInt32]$len)        # image data size
    $bw.Write([UInt32]$offset)     # image data offset
    $offset += $len
}
foreach ($img in $images) { $bw.Write($img) }
$bw.Flush()

$dest = Join-Path $PSScriptRoot 'taskbardivider.ico'
[System.IO.File]::WriteAllBytes($dest, $out.ToArray())
$bw.Dispose(); $out.Dispose()

Write-Host "Wrote $dest ($((Get-Item $dest).Length) bytes, sizes: $($sizes -join ', '))"
