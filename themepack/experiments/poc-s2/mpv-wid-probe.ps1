$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-wid-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class WidProbe {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, EnumProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Desc(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); RECT r; GetWindowRect(h, out r); return string.Format("hwnd=0x{0:X} class={1} title='{2}' pid={3} vis={4} style=0x{5:X8} ex=0x{6:X8} rect=({7},{8})-({9},{10}) parent=0x{11:X}", h.ToInt64(), ClassOf(h), TitleOf(h), pid, IsWindowVisible(h), GetWindowLongPtr(h,-16).ToInt64(), GetWindowLongPtr(h,-20).ToInt64(), r.L,r.T,r.R,r.B, GetParent(h).ToInt64()); }
    public static IntPtr Progman() { return FindWindow("Progman", null); }
    public static IntPtr DefView() { return FindWindowEx(Progman(), IntPtr.Zero, "SHELLDLL_DefView", null); }
    public static IntPtr FindMpv() {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, x) => { if (ClassOf(h) == "mpv" || TitleOf(h).Contains("ThemePackS2")) { found = h; return false; } EnumChildWindows(h, (c, y) => { if (ClassOf(c) == "mpv" || TitleOf(c).Contains("ThemePackS2")) { found = c; return false; } return true; }, IntPtr.Zero); return found == IntPtr.Zero; }, IntPtr.Zero);
        return found;
    }
    public static string Tree() { var sb = new StringBuilder(); sb.AppendLine("Progman: " + Desc(Progman())); EnumChildWindows(Progman(), (h, x) => { sb.AppendLine("  child: " + Desc(h)); return true; }, IntPtr.Zero); return sb.ToString(); }
    public static string[] MpvWindows() { var l = new List<string>(); EnumWindows((h, x) => { if (ClassOf(h) == "mpv" || TitleOf(h).Contains("ThemePackS2") || TitleOf(h).Contains("mpv")) l.Add("TOP " + Desc(h)); EnumChildWindows(h, (c, y) => { if (ClassOf(c) == "mpv") l.Add("CHILD " + Desc(c)); return true; }, IntPtr.Zero); return true; }, IntPtr.Zero); return l.ToArray(); }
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
function StopMpv { Get-Process mpv -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 900 }
Get-Process mpv,OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 1000
$mpv = 'C:\ThemePack\s2\mpv.exe'; $vid = 'C:\ThemePack\s2\test-pattern.mp4'; $prog = [WidProbe]::Progman(); $def = [WidProbe]::DefView()
L "progman=0x$($prog.ToInt64().ToString('X')) defview=0x$($def.ToInt64().ToString('X'))"
$base = @('--no-config','--loop-file=inf','--no-osc','--no-input-default-bindings','--no-border','--force-window=yes','--volume=0','--mute=yes','--title=ThemePackS2Mpv','--geometry=1920x1080+0+0')

# Mode 0: mpv's own desktop mode --wid=0
StopMpv
$a0 = @('--wid=0') + $base + @($vid)
$p0 = Start-Process -FilePath $mpv -ArgumentList $a0 -PassThru
L "mode --wid=0 started pid=$($p0.Id)"
Start-Sleep -Seconds 5
L "mode --wid=0 exited=$($p0.HasExited)"; foreach ($w in ([WidProbe]::MpvWindows())) { L "  mpvwin: $w" }
L '=== tree during --wid=0 ==='; foreach ($l in ([WidProbe]::Tree() -split "`n")) { L $l.TrimEnd() }
Shot '01-wid0.png'
StopMpv

# Mode P: mpv --wid=Progman; mpv creates child itself; then place below DefView.
$aP = @("--wid=$($prog.ToInt64())") + $base + @($vid)
$pP = Start-Process -FilePath $mpv -ArgumentList $aP -PassThru
L "mode --wid=Progman started pid=$($pP.Id)"
Start-Sleep -Seconds 4
foreach ($w in ([WidProbe]::MpvWindows())) { L "  mpvwin: $w" }
$m = [WidProbe]::FindMpv(); L "mode --wid=Progman chosen mpv=0x$($m.ToInt64().ToString('X'))"
if ($m -ne [IntPtr]::Zero) {
    [WidProbe]::SetWindowPos($m, $def, 0, 0, 1920, 1080, 0x0010 -bor 0x0020 -bor 0x0040) | Out-Null
    [WidProbe]::SetWindowPos($m, $def, 0, 0, 1920, 1080, 0x0010 -bor 0x0020 -bor 0x0040) | Out-Null
    Start-Sleep -Milliseconds 2500
    L "after z-order: $([WidProbe]::Desc($m))"
    L '=== tree during --wid=Progman ==='; foreach ($l in ([WidProbe]::Tree() -split "`n")) { L $l.TrimEnd() }
    Shot '02-wid-progman.png'
    Start-Sleep -Milliseconds 1500
    Shot '03-wid-progman-later.png'
}
StopMpv

# Mode D: mpv --wid=DefView; z-order below FolderView.
$folder = [WidProbe]::FindWindowEx($def, [IntPtr]::Zero, 'SysListView32', $null)
$aD = @("--wid=$($def.ToInt64())") + $base + @($vid)
$pD = Start-Process -FilePath $mpv -ArgumentList $aD -PassThru
L "mode --wid=DefView started pid=$($pD.Id)"
Start-Sleep -Seconds 4
foreach ($w in ([WidProbe]::MpvWindows())) { L "  mpvwin: $w" }
$mD = [WidProbe]::FindMpv(); L "mode --wid=DefView chosen mpv=0x$($mD.ToInt64().ToString('X'))"
if ($mD -ne [IntPtr]::Zero) {
    [WidProbe]::SetWindowPos($mD, $folder, 0, 0, 1920, 1080, 0x0010 -bor 0x0020 -bor 0x0040) | Out-Null
    Start-Sleep -Milliseconds 2500
    L "after z-order: $([WidProbe]::Desc($mD))"
    L '=== tree during --wid=DefView ==='; foreach ($l in ([WidProbe]::Tree() -split "`n")) { L $l.TrimEnd() }
    Shot '04-wid-defview.png'
    Start-Sleep -Milliseconds 1500
    Shot '05-wid-defview-later.png'
}
StopMpv
Shot '06-after-stop.png'
$log | Set-Content -LiteralPath (Join-Path $outDir 'wid-log.txt') -Encoding UTF8
$log
