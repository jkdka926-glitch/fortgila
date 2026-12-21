# Downscales a PNG so it can be reviewed (smaller file size).
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File Fortgila\Tools\shrink.ps1 -In a.png -Out b.jpg
param([string]$In, [string]$Out, [int]$Width = 1024)
Add-Type -AssemblyName System.Drawing
$src = [System.Drawing.Image]::FromFile($In)
$h = [int]($src.Height * $Width / $src.Width)
$bmp = New-Object System.Drawing.Bitmap $Width, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.DrawImage($src, 0, 0, $Width, $h)
$enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
$p = New-Object System.Drawing.Imaging.EncoderParameters 1
$p.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), 82L
$bmp.Save($Out, $enc, $p)
$g.Dispose(); $bmp.Dispose(); $src.Dispose()
Write-Output "SHRUNK $Out"
