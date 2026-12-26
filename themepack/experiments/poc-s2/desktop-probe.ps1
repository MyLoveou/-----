$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-desktop-probe-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class DeskProbe {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Desc(IntPtr h, int z) {
        uint pid; GetWindowThreadProcessId(h, out pid); RECT r; GetWindowRect(h, out r);
        long style = GetWindowLongPtr(h, -16).ToInt64(); long ex = GetWindowLongPtr(h, -20).ToInt64();
        return string.Format("z={0} hwnd=0x{1:X} class={2} title='{3}' pid={4} vis={5} style=0x{6:X8} ex=0x{7:X8} rect=({8},{9})-({10},{11}) parent=0x{12:X}", z, h.ToInt64(), ClassOf(h), TitleOf(h), pid, IsWindowVisible(h), style, ex, r.L, r.T, r.R, r.B, GetParent(h).ToInt64());
    }
    public static string[] Top() {
        var list = new List<string>(); int z = 0;
        EnumWindows((h, l) => { string c = ClassOf(h); if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "SHELLDLL_DefView" || c == "SysListView32" || c == "ApplicationFrameWindow") list.Add(Desc(h, z)); z++; return true; }, IntPtr.Zero);
        return list.ToArray();
    }
    public static string[] Children(IntPtr p) {
        var list = new List<string>(); int z = 0;
        EnumChildWindows(p, (h, l) => { list.Add(Desc(h, z)); z++; return true; }, IntPtr.Zero);
        return list.ToArray();
    }
    public static string Tree() {
        var sb = new StringBuilder();
        IntPtr prog = FindWindow("Progman", null);
        sb.AppendLine("== TOP (selected classes, EnumWindows z-order; z=0 topmost)");
        foreach (var s in Top()) sb.AppendLine(s);
        sb.AppendLine("== Progman children (hwnd=0x" + prog.ToInt64().ToString("X") + ")");
        foreach (var s in Children(prog)) sb.AppendLine(s);
        int idx = 0;
        EnumWindows((h, l) => {
            if (ClassOf(h) == "WorkerW") { sb.AppendLine("== WorkerW children #" + idx + " hwnd=0x" + h.ToInt64().ToString("X")); foreach (var s in Children(h)) sb.AppendLine(s); idx++; }
            return true;
        }, IntPtr.Zero);
        return sb.ToString();
    }
}
"@
$log = New-Object System.Collections.Generic.List[string]
function L([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
try {
    L "session=$((Get-Process -Id $PID).SessionId)"
    L '=== BEFORE 0x052C ==='
    foreach ($l in ([DeskProbe]::Tree() -split "`n")) { L $l.TrimEnd() }
    $res = [IntPtr]::Zero; $ok = [DeskProbe]::SendMessageTimeout([DeskProbe]::FindWindow('Progman', $null), 0x052C, [IntPtr]0xD, [IntPtr]1, 2, 1000, [ref]$res)
    L "=== sent 0x052C to Progman: ok=$ok result=$($res.ToInt64()) ==="
    Start-Sleep -Milliseconds 800
    L '=== AFTER 0x052C ==='
    foreach ($l in ([DeskProbe]::Tree() -split "`n")) { L $l.TrimEnd() }
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save((Join-Path $outDir 'desktop-baseline.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    L 'screenshot=desktop-baseline.png'
} catch { L "ERROR: $($_.Exception.Message)"; L $_.ScriptStackTrace }
$log | Set-Content -LiteralPath (Join-Path $outDir 'desktop-tree.txt') -Encoding UTF8
$log
