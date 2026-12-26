$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-reverse-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class RevProbe {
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
    [DllImport("user32.dll")] public static extern IntPtr SetParent(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Desc(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); RECT r; GetWindowRect(h, out r); return string.Format("hwnd=0x{0:X} class={1} title='{2}' pid={3} vis={4} style=0x{5:X8} ex=0x{6:X8} rect=({7},{8})-({9},{10}) parent=0x{11:X}", h.ToInt64(), ClassOf(h), TitleOf(h), pid, IsWindowVisible(h), GetWindowLongPtr(h,-16).ToInt64(), GetWindowLongPtr(h,-20).ToInt64(), r.L,r.T,r.R,r.B, GetParent(h).ToInt64()); }
    public static IntPtr Progman() { return FindWindow("Progman", null); }
    public static IntPtr DefView() { return FindWindowEx(Progman(), IntPtr.Zero, "SHELLDLL_DefView", null); }
    public static IntPtr FindMpv() { IntPtr r = IntPtr.Zero; EnumWindows((h, x) => { if (ClassOf(h) == "mpv" || TitleOf(h).Contains("ThemePackS2")) { r = h; return false; } return true; }, IntPtr.Zero); return r; }
    public static string Tree() { var sb = new StringBuilder(); sb.AppendLine("Progman: " + Desc(Progman())); EnumChildWindows(Progman(), (h, x) => { sb.AppendLine("  child: " + Desc(h)); return true; }, IntPtr.Zero); return sb.ToString(); }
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
$mpvArgs = @('--no-config','--loop-file=inf','--no-osc','--no-input-default-bindings','--no-border','--force-window=yes','--volume=0','--mute=yes','--title=ThemePackS2Mpv','--geometry=1920x1080+0+0',$vid)
$p = Start-Process -FilePath $mpv -ArgumentList $mpvArgs -PassThru
L "started mpv pid=$($p.Id)"
Start-Sleep -Seconds 4
$hwnd = [RevProbe]::FindMpv(); $prog = [RevProbe]::Progman(); $def = [RevProbe]::DefView()
L "mpv=0x$($hwnd.ToInt64().ToString('X')) progman=0x$($prog.ToInt64().ToString('X')) defview=0x$($def.ToInt64().ToString('X'))"
Shot '01-mpv-top-level.png'
$moved = $false
try {
    if ($def -ne [IntPtr]::Zero -and $hwnd -ne [IntPtr]::Zero) {
        $old = [RevProbe]::SetParent($def, $hwnd); L "E: SetParent(DefView -> mpv) oldParent=0x$($old.ToInt64().ToString('X'))"
        $moved = $true
        $ok = [RevProbe]::SetWindowPos($def, [IntPtr]::Zero, 0, 0, 1920, 1080, 0x0010 -bor 0x0020 -bor 0x0040)
        L "E: SetWindowPos(DefView top) ok=$ok"
        Start-Sleep -Milliseconds 2500
        L "DefView now: $([RevProbe]::Desc($def))"
        L "mpv now: $([RevProbe]::Desc($hwnd))"
        L '=== Progman tree during E ==='; foreach ($l in ([RevProbe]::Tree() -split "`n")) { L $l.TrimEnd() }
        L "foreground=$([RevProbe]::ClassOf([RevProbe]::GetForegroundWindow())) '$([RevProbe]::TitleOf([RevProbe]::GetForegroundWindow()))'"
        Shot '02-reverse-defview-under-mpv.png'
        Start-Sleep -Seconds 2
        Shot '03-reverse-later.png'
    }
} catch { L "E ERROR: $($_.Exception.Message)" }
finally {
    if ($moved) {
        $old = [RevProbe]::SetParent($def, $prog); L "restore: SetParent(DefView -> Progman) oldParent=0x$($old.ToInt64().ToString('X'))"
        [RevProbe]::SetWindowPos($def, [IntPtr]::Zero, 0, 0, 1920, 1080, 0x0010 -bor 0x0020 -bor 0x0040) | Out-Null
        Start-Sleep -Milliseconds 1200
        L "DefView restored: $([RevProbe]::Desc($def))"
        Shot '04-restored.png'
    }
    Get-Process mpv -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 800
    L '=== tree after stop ==='; foreach ($l in ([RevProbe]::Tree() -split "`n")) { L $l.TrimEnd() }
    Shot '05-after-stop.png'
}
$log | Set-Content -LiteralPath (Join-Path $outDir 'reverse-log.txt') -Encoding UTF8
$log
