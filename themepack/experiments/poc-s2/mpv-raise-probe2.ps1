$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-attach-04'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class AltProbe {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, EnumProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
    [DllImport("user32.dll", EntryPoint="SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int idx, IntPtr v);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll")] public static extern IntPtr SetParent(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Desc(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); RECT r; GetWindowRect(h, out r); long st = GetWindowLongPtr(h, -16).ToInt64(); long ex = GetWindowLongPtr(h, -20).ToInt64(); return string.Format("hwnd=0x{0:X} class={1} title='{2}' pid={3} vis={4} style=0x{5:X8} ex=0x{6:X8} rect=({7},{8})-({9},{10}) parent=0x{11:X}", h.ToInt64(), ClassOf(h), TitleOf(h), pid, IsWindowVisible(h), st, ex, r.L, r.T, r.R, r.B, GetParent(h).ToInt64()); }
    public static IntPtr Progman() { return FindWindow("Progman", null); }
    public static IntPtr DefView() { return FindWindowEx(Progman(), IntPtr.Zero, "SHELLDLL_DefView", null); }
    public static IntPtr FolderView() { return FindWindowEx(DefView(), IntPtr.Zero, "SysListView32", null); }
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
$mpvArgs = @('--no-config','--loop-file=inf','--no-osc','--no-input-default-bindings','--no-border','--force-window=yes','--volume=0','--mute=yes','--title=ThemePackS2Mpv','--geometry=640x360+40+40',$vid)
$p = Start-Process -FilePath $mpv -ArgumentList $mpvArgs -PassThru
L "started mpv pid=$($p.Id)"
Start-Sleep -Seconds 4
$hwnd = [AltProbe]::FindMpv(); $prog = [AltProbe]::Progman(); $def = [AltProbe]::DefView(); $folder = [AltProbe]::FolderView()
L "mpv=0x$($hwnd.ToInt64().ToString('X')) progman=0x$($prog.ToInt64().ToString('X')) defview=0x$($def.ToInt64().ToString('X')) folder=0x$($folder.ToInt64().ToString('X'))"
if ($hwnd -ne [IntPtr]::Zero -and $prog -ne [IntPtr]::Zero) {
    # Mode A: plain WS_CHILD of Progman below DefView (NO WS_EX_LAYERED).
    $st = [AltProbe]::GetWindowLongPtr($hwnd, -16).ToInt64()
    $newSt = ($st -band (-bnot 0x80000000)) -bor 0x40000000
    [AltProbe]::SetWindowLongPtr($hwnd, -16, [IntPtr]$newSt) | Out-Null
    [AltProbe]::SetParent($hwnd, $prog) | Out-Null
    $ok = [AltProbe]::SetWindowPos($hwnd, $def, 0, 0, 1920, 1080, 0x0010 -bor 0x0020 -bor 0x0040)
    L "mode A plain child of Progman below DefView ok=$ok style=0x$($newSt.ToString('X8'))"
    Start-Sleep -Milliseconds 2500
    L ([AltProbe]::Desc($hwnd)); L "foreground=$([AltProbe]::ClassOf([AltProbe]::GetForegroundWindow())) '$([AltProbe]::TitleOf([AltProbe]::GetForegroundWindow()))'"
    Shot 'A-progman-plain.png'
    # Mode B: plain WS_CHILD of DefView below FolderView.
    [AltProbe]::SetParent($hwnd, $def) | Out-Null
    $ok2 = [AltProbe]::SetWindowPos($hwnd, $folder, 0, 0, 1920, 1080, 0x0010 -bor 0x0020 -bor 0x0040)
    L "mode B plain child of DefView below FolderView ok=$ok2"
    Start-Sleep -Milliseconds 2500
    L ([AltProbe]::Desc($hwnd))
    Shot 'B-defview-plain.png'
    Start-Sleep -Milliseconds 1200
    Shot 'B-defview-plain-later.png'
}
Get-Process mpv -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 800
L '=== tree after stop ==='; foreach ($l in ([AltProbe]::Tree() -split "`n")) { L $l.TrimEnd() }
Shot 'C-after-stop.png'
$log | Set-Content -LiteralPath (Join-Path $outDir 'attach-log.txt') -Encoding UTF8
$log
