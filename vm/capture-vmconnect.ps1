param([string]$Out = (Join-Path $PSScriptRoot 'vmconnect-shot.png'))
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class VmWinShot {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
}
"@
$proc = Get-Process vmconnect -ErrorAction Stop | Sort-Object StartTime -Descending | Select-Object -First 1
$hwnd = $proc.MainWindowHandle
$r = New-Object VmWinShot+RECT
[VmWinShot]::GetWindowRect($hwnd, [ref]$r) | Out-Null
$w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
Write-Output "vmconnect pid=$($proc.Id) hwnd=$hwnd rect=$($r.Left),$($r.Top) ${w}x${h}"
if ($w -lt 10 -or $h -lt 10) { throw 'vmconnect window has no usable bounds' }
$bmp = New-Object System.Drawing.Bitmap($w, $h)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
$ok = [VmWinShot]::PrintWindow($hwnd, $hdc, 2)
$g.ReleaseHdc($hdc); $g.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Output "PrintWindow=$ok saved=$Out"
