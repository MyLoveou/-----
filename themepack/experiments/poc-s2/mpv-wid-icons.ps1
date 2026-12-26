$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-wid-02'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class IconProbe {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Fg() { return ClassOf(GetForegroundWindow()) + " | " + TitleOf(GetForegroundWindow()); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(200); mouse_event(2,0,0,0,UIntPtr.Zero); System.Threading.Thread.Sleep(90); mouse_event(4,0,0,0,UIntPtr.Zero); }
    public static void DoubleClick(int x, int y) { Click(x,y); System.Threading.Thread.Sleep(120); Click(x,y); }
    public static string[] VisibleTops() { var l = new List<string>(); EnumWindows((h, x) => { if (IsWindowVisible(h)) { string c = ClassOf(h); if (c == "mpv" || c == "mpv-smtc" || c == "CabinetWClass" || c == "Progman") l.Add(c + " | " + TitleOf(h)); } return true; }, IntPtr.Zero); return l.ToArray(); }
}
"@
$log = New-Object System.Collections.Generic.List[string]
function L([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
function Shot([string]$name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save((Join-Path $outDir $name), [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose(); L "shot $name"
}
Get-Process mpv,OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 1200
$mpv = 'C:\ThemePack\s2\mpv.exe'; $vid = 'C:\ThemePack\s2\test-pattern.mp4'
$mpvArgs = @('--wid=0','--no-config','--loop-file=inf','--no-osc','--no-input-default-bindings','--no-border','--force-window=yes','--volume=0','--mute=yes','--title=ThemePackS2Mpv','--geometry=1920x1080+0+0',$vid)
$p = Start-Process -FilePath $mpv -ArgumentList $mpvArgs -PassThru
L "started mpv --wid=0 pid=$($p.Id)"
Start-Sleep -Seconds 5
L "after launch foreground=$([IconProbe]::Fg())"
L '--- visible top windows'; foreach ($w in ([IconProbe]::VisibleTops())) { L "  $w" }
Shot '01-video-under-icons.png'
[IconProbe]::DoubleClick(36, 36)
Start-Sleep -Milliseconds 2200
L "after double-click RecycleBin foreground=$([IconProbe]::Fg())"
L '--- visible top windows after icon click'; foreach ($w in ([IconProbe]::VisibleTops())) { L "  $w" }
Shot '02-after-icon-doubleclick.png'
[System.Windows.Forms.SendKeys]::SendWait('%{F4}'); Start-Sleep -Milliseconds 900
L "after alt+f4 foreground=$([IconProbe]::Fg())"
Get-Process mpv -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 900
L '--- visible top windows after mpv stop'; foreach ($w in ([IconProbe]::VisibleTops())) { L "  $w" }
Shot '03-after-stop.png'
$log | Set-Content -LiteralPath (Join-Path $outDir 'icons-log.txt') -Encoding UTF8
$log
