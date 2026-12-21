# Captures the Fortgila window to a PNG for visual review.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File Fortgila\Tools\screenshot.ps1 -Out C:\Temp\fortgila.png -WaitSec 12
param(
  [string]$Exe = "",
  [string]$Out = "$env:TEMP\fortgila-shot.png",
  [int]$WaitSec = 12,
  [string]$GameArgs = "-fortgilaTest -fortgilaScript -screen-fullscreen 0 -screen-width 1280 -screen-height 720",
  [string]$LogPath = "",
  [string]$Marker = "",
  [int]$MarkerTimeoutSec = 180
)
$ErrorActionPreference = "Stop"
if ($Exe -eq "") { $Exe = Join-Path $PSScriptRoot "..\Builds\Windows\Fortgila.exe" }
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Win32FG {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
"@
$p = Start-Process -FilePath $Exe -ArgumentList $GameArgs -PassThru
if ($Marker -ne "" -and $LogPath -ne "") {
  # Wait until the client log contains the marker (e.g. MATCH_END), then capture.
  $deadline = (Get-Date).AddSeconds($MarkerTimeoutSec)
  while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 500
    if ((Test-Path $LogPath) -and (Select-String -Path $LogPath -SimpleMatch -Pattern $Marker -Quiet)) { break }
  }
  Start-Sleep -Milliseconds 900
} else {
  Start-Sleep -Seconds $WaitSec
}
$p.Refresh()
$h = $p.MainWindowHandle
if ($h -eq [IntPtr]::Zero) { Write-Output "NO_WINDOW"; Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; exit 1 }
[Win32FG]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Milliseconds 700
$r = New-Object Win32FG+RECT
[Win32FG]::GetWindowRect($h, [ref]$r) | Out-Null
$w = $r.Right - $r.Left; $hh = $r.Bottom - $r.Top
if ($w -lt 50 -or $hh -lt 50) { Write-Output "BAD_RECT $w x $hh"; Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; exit 1 }
$bmp = New-Object System.Drawing.Bitmap $w, $hh
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size $w, $hh))
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
Write-Output "SAVED $Out ($w x $hh)"
