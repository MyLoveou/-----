$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-attach-03'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class AuthProbe {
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
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Desc(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); RECT r; GetWindowRect(h, out r); long st = GetWindowLongPtr(h, -16).ToInt64(); long ex = GetWindowLongPtr(h, -20).ToInt64(); return string.Format("hwnd=0x{0:X} class={1} title='{2}' pid={3} vis={4} style=0x{5:X8} ex=0x{6:X8} rect=({7},{8})-({9},{10}) parent=0x{11:X}", h.ToInt64(), ClassOf(h), TitleOf(h), pid, IsWindowVisible(h), st, ex, r.L, r.T, r.R, r.B, GetParent(h).ToInt64()); }
    public static string[] MpvWindows() { var l = new List<string>(); EnumWindows((h, x) => { string c = ClassOf(h); string t = TitleOf(h); if (c == "mpv" || t.Contains("ThemePackS2")) l.Add(Desc(h)); return true; }, IntPtr.Zero); return l.ToArray(); }
    public static IntPtr FindMpv() { IntPtr r = IntPtr.Zero; EnumWindows((h, x) => { if (ClassOf(h) == "mpv" || TitleOf(h).Contains("ThemePackS2")) { r = h; return false; } return true; }, IntPtr.Zero); return r; }
    public static IntPtr Progman() { return FindWindow("Progman", null); }
    public static IntPtr DefView() { return FindWindowEx(Progman(), IntPtr.Zero, "SHELLDLL_DefView", null); }
    public static string ProgmanTree() { var sb = new StringBuilder(); IntPtr p = Progman(); sb.AppendLine("Progman: " + Desc(p)); EnumChildWindows(p, (h, x) => { sb.AppendLine("  child: " + Desc(h)); return true; }, IntPtr.Zero); return sb.ToString(); }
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
$wins = [AuthProbe]::MpvWindows(); L '=== mpv windows before ==='; foreach ($w in $wins) { L $w }
$hwnd = [AuthProbe]::FindMpv(); L "chosen mpv hwnd=0x$($hwnd.ToInt64().ToString('X'))"
Shot '01-top-level-mpv.png'
if ($hwnd -ne [IntPtr]::Zero) {
    $prog = [AuthProbe]::Progman()
    $def = [AuthProbe]::DefView()
    L "progman=0x$($prog.ToInt64().ToString('X')) defview=0x$($def.ToInt64().ToString('X'))"
    # raised-desktop A': WS_EX_LAYERED alpha 255 BEFORE SetParent; add WS_CHILD; reparent to Progman; insert below DefView.
    $ex = [AuthProbe]::GetWindowLongPtr($hwnd, -20).ToInt64()
    $newEx = $ex -bor 0x00080000
    [AuthProbe]::SetWindowLongPtr($hwnd, -20, [IntPtr]$newEx) | Out-Null
    [AuthProbe]::SetLayeredWindowAttributes($hwnd, 0, 255, 2) | Out-Null
    $st = [AuthProbe]::GetWindowLongPtr($hwnd, -16).ToInt64()
    $newSt = ($st -band (-bnot 0x80000000)) -bor 0x40000000
    [AuthProbe]::SetWindowLongPtr($hwnd, -16, [IntPtr]$newSt) | Out-Null
    L "styles before attach: style=0x$($st.ToString('X8')) ex=0x$($ex.ToString('X8')) -> style=0x$($newSt.ToString('X8')) ex=0x$($newEx.ToString('X8'))"
    $oldParent = [AuthProbe]::SetParent($hwnd, $prog); L "SetParent -> oldParent=0x$($oldParent.ToInt64().ToString('X'))"
    $ok = [AuthProbe]::SetWindowPos($hwnd, $def, 0, 0, 1920, 1080, 0x0010 -bor 0x0020 -bor 0x0040)
    L "SetWindowPos after=defView ok=$ok flags=NOACTIVATE|FRAMECHANGED|SHOWWINDOW"
    Start-Sleep -Milliseconds 2500
    L "mpv window after attach: $([AuthProbe]::Desc($hwnd))"
    L "foreground after attach: class=$([AuthProbe]::ClassOf([AuthProbe]::GetForegroundWindow())) title='$([AuthProbe]::TitleOf([AuthProbe]::GetForegroundWindow()))'"
    L '=== Progman tree after attach ==='; foreach ($l in ([AuthProbe]::ProgmanTree() -split "`n")) { L $l.TrimEnd() }
    Shot '02-raised-attached.png'
    Start-Sleep -Seconds 2
    Shot '03-raised-attached-later.png'
    if (-not $p.HasExited) { L "mpv still alive pid=$($p.Id)" }
}
Get-Process mpv -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 700
L '=== Progman tree after mpv stop ==='; foreach ($l in ([AuthProbe]::ProgmanTree() -split "`n")) { L $l.TrimEnd() }
Shot '04-after-stop.png'
$log | Set-Content -LiteralPath (Join-Path $outDir 'attach-log.txt') -Encoding UTF8
$log
