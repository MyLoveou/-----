$ErrorActionPreference='Continue'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class SelDpi150b {
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int n);
    public static string FgTitle() { var b = new StringBuilder(512); GetWindowText(GetForegroundWindow(), b, 512); return b.ToString(); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(180); mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(100); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
}
"@
[SelDpi150b]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$outDir='C:\ThemePack\evidence\s1-dpi-150-win32-01'
$log=New-Object System.Collections.Generic.List[string]
function L([string]$s){ $log.Add("$(Get-Date -Format o) $s") }
function Shot([string]$name){ $b=[System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $bmp=New-Object System.Drawing.Bitmap $b.Width,$b.Height; $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location,[System.Drawing.Point]::Empty,$b.Size); $bmp.Save((Join-Path $outDir $name),[System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose(); L "shot $name" }
Get-Process OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 1200
[SelDpi150b]::Click(1657, 1040); Start-Sleep -Milliseconds 1200
L "menu fg=$([SelDpi150b]::FgTitle())"
[SelDpi150b]::Click(1600, 860); Start-Sleep -Milliseconds 1300
L "selected fg=$([SelDpi150b]::FgTitle())"; Shot '02-after-select.png'
[System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 300
Shot '03-after-esc.png'
$log | Set-Content -LiteralPath (Join-Path $outDir 'select-log.txt') -Encoding UTF8
$log
