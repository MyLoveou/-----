$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class DpiProbe {
    [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("gdi32.dll")] public static extern int GetDeviceCaps(IntPtr hdc, int index);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hwnd);
    public static int LogPixelsX() { return GetDeviceCaps(GetDC(IntPtr.Zero), 88); }
}
"@
$out = 'C:\ThemePack\evidence\s1-dpi-probe-after.txt'
"time=$(Get-Date -Format o)" | Set-Content -LiteralPath $out -Encoding UTF8
"session=$((Get-Process -Id $PID).SessionId)" | Add-Content $out -Encoding UTF8
"GetDpiForSystem=$([DpiProbe]::GetDpiForSystem())" | Add-Content $out -Encoding UTF8
"GetDpiForWindow(desktop)=$([DpiProbe]::GetDpiForWindow([DpiProbe]::GetDesktopWindow()))" | Add-Content $out -Encoding UTF8
"GetDpiForWindow(foreground)=$([DpiProbe]::GetDpiForWindow([DpiProbe]::GetForegroundWindow()))" | Add-Content $out -Encoding UTF8
"LogPixelsX=$([DpiProbe]::LogPixelsX())" | Add-Content $out -Encoding UTF8
"primaryScreen=$([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width)x$([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Height)" | Add-Content $out -Encoding UTF8
"AppliedDPI=$((Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -ErrorAction SilentlyContinue).AppliedDPI)" | Add-Content $out -Encoding UTF8
"PerMonitor=$(Get-ChildItem 'HKCU:\Control Panel\Desktop\PerMonitorSettings' -ErrorAction SilentlyContinue | ForEach-Object { $_.PSChildName + ':' + (Get-ItemProperty $_.PSPath).DpiValue })" | Add-Content $out -Encoding UTF8
$pf = 'C:\ThemePack\evidence\s1-dpi-probe-after.png'
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
$bmp.Save($pf, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Get-Content -LiteralPath $out -Raw
