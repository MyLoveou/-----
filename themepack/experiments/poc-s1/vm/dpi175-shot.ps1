$ErrorActionPreference='Continue'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class DpiShot {
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder s, int n);
    public static string FgTitle() { var b = new System.Text.StringBuilder(512); GetWindowText(GetForegroundWindow(), b, 512); return b.ToString(); }
}
"@
[DpiShot]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
Start-Sleep -Milliseconds 800
$out='C:\ThemePack\evidence\s1-dpi-175-win32-01\desktop.txt'
"time=$(Get-Date -Format o)" | Set-Content -LiteralPath $out -Encoding UTF8
"session=$((Get-Process -Id $PID).SessionId)" | Add-Content $out -Encoding UTF8
"GetDpiForWindow(desktop)=$([DpiShot]::GetDpiForWindow([DpiShot]::GetDesktopWindow()))" | Add-Content $out -Encoding UTF8
"GetDpiForWindow(foreground)=$([DpiShot]::GetDpiForWindow([DpiShot]::GetForegroundWindow()))" | Add-Content $out -Encoding UTF8
"foreground=$([DpiShot]::FgTitle())" | Add-Content $out -Encoding UTF8
"Screen=$([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width)x$([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Height)" | Add-Content $out -Encoding UTF8
$b=[System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp=New-Object System.Drawing.Bitmap $b.Width,$b.Height
$g=[System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($b.Location,[System.Drawing.Point]::Empty,$b.Size)
$bmp.Save('C:\ThemePack\evidence\s1-dpi-175-win32-01\desktop.png',[System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Get-Content -LiteralPath $out -Raw
