# Crops a rectangle from a PNG and scales it up for close inspection.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File Fortgila\Tools\crop.ps1 -In a.png -Out b.png -X 0 -Y 0 -W 400 -H 200 -Scale 2
param([string]$In, [string]$Out, [int]$X = 0, [int]$Y = 0, [int]$W = 400, [int]$H = 200, [int]$Scale = 2)
Add-Type -AssemblyName System.Drawing
$src = [System.Drawing.Image]::FromFile($In)
$bmp = New-Object System.Drawing.Bitmap ($W * $Scale), ($H * $Scale)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$dest = New-Object System.Drawing.Rectangle 0, 0, ($W * $Scale), ($H * $Scale)
$g.DrawImage($src, $dest, (New-Object System.Drawing.Rectangle $X, $Y, $W, $H), [System.Drawing.GraphicsUnit]::Pixel)
$g.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose(); $src.Dispose()
Write-Output "CROPPED $Out"
