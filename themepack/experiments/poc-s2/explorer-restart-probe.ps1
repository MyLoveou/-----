$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-explorer-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class ExplProbe {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, EnumProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Fg() { return ClassOf(GetForegroundWindow()) + " | " + TitleOf(GetForegroundWindow()); }
    public static string Tree() {
        var sb = new StringBuilder();
        IntPtr p = FindWindow("Progman", null);
        sb.AppendLine("Progman=0x" + p.ToInt64().ToString("X") + " pid=" + PidOf(p));
        EnumChildWindows(p, (h, x) => { sb.AppendLine("  child class=" + ClassOf(h) + " pid=" + PidOf(h) + " vis=" + IsWindowVisible(h) + " title='" + TitleOf(h) + "'"); return true; }, IntPtr.Zero);
        var tops = new List<string>();
        EnumWindows((h, x) => { string c = ClassOf(h); if (c == "WorkerW" || c == "mpv" || c == "Shell_TrayWnd") tops.Add(c + "(pid=" + PidOf(h) + ",vis=" + IsWindowVisible(h) + ")"); return true; }, IntPtr.Zero);
        sb.AppendLine("tops: " + string.Join(" ", tops));
        return sb.ToString();
    }
    public static string PidOf(IntPtr h) { if (h == IntPtr.Zero) return "0"; uint pid; GetWindowThreadProcessId(h, out pid); return pid.ToString(); }
}
"@
$log = New-Object System.Collections.Generic.List[string]
function L([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
function Shot([string]$name) {
    try {
        $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
        $bmp.Save((Join-Path $outDir $name), [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose(); L "shot $name"
    } catch { L "shot $name ERROR $($_.Exception.Message)" }
}
function DumpTree([string]$tag) { L "--- tree $tag"; foreach ($l in ([ExplProbe]::Tree() -split "`n")) { L $l.TrimEnd() } }
function MpvInfo { $ps = @(Get-Process mpv -ErrorAction SilentlyContinue); L "mpv procs=$($ps.Count) pids=$((($ps | ForEach-Object Id) -join ','))"; return $ps }
function StartVideo {
    $mpv = 'C:\ThemePack\s2\mpv.exe'; $vid = 'C:\ThemePack\s2\test-pattern.mp4'
    $mpvArgs = @('--wid=0','--no-config','--loop-file=inf','--no-osc','--no-input-default-bindings','--no-border','--force-window=yes','--volume=0','--mute=yes','--title=ThemePackS2Mpv','--geometry=1920x1080+0+0',$vid)
    $p = Start-Process -FilePath $mpv -ArgumentList $mpvArgs -PassThru
    L "started mpv pid=$($p.Id)"
    Start-Sleep -Seconds 5
}
Get-Process mpv,OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 1200
L "initial explorer pids=$(((Get-Process explorer -ErrorAction SilentlyContinue | ForEach-Object Id) -join ','))"
StartVideo
MpvInfo | Out-Null; DumpTree 'before explorer restart'; L "fg=$([ExplProbe]::Fg())"; Shot '01-before.png'
$oldExplorer = @(Get-Process explorer -ErrorAction SilentlyContinue | ForEach-Object Id)
L "killing explorer pids=$($oldExplorer -join ',')"
Get-Process explorer -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$deadline = (Get-Date).AddSeconds(20); $newExplorer = $null
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 500
    $now = @(Get-Process explorer -ErrorAction SilentlyContinue | ForEach-Object Id)
    if ($now.Count -gt 0 -and (Compare-Object $oldExplorer $now -ErrorAction SilentlyContinue)) { $newExplorer = $now; break }
}
L "new explorer pids=$($newExplorer -join ',') after $([int]((Get-Date)-$deadline).TotalSeconds)s"
Start-Sleep -Seconds 4
MpvInfo | Out-Null; DumpTree 'after explorer restart'; L "fg=$([ExplProbe]::Fg())"; Shot '02-after-explorer-restart.png'
Start-Sleep -Seconds 2; Shot '03-after-explorer-restart-later.png'; MpvInfo | Out-Null
Get-Process mpv -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 1200
L '--- after killing old mpv'; DumpTree 'after old mpv kill'; Shot '04-after-old-mpv-kill.png'
StartVideo
MpvInfo | Out-Null; DumpTree 'after mpv relaunch'; L "fg=$([ExplProbe]::Fg())"; Shot '05-after-relaunch.png'
Start-Sleep -Seconds 2; Shot '06-relaunch-later.png'
Get-Process mpv -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 1000
DumpTree 'after final stop'; Shot '07-after-final-stop.png'
$log | Set-Content -LiteralPath (Join-Path $outDir 'explorer-log.txt') -Encoding UTF8
$log
