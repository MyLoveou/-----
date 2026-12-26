$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-desktop-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class DeskSwitchNative {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Fg() { IntPtr h = GetForegroundWindow(); return "0x" + h.ToInt64().ToString("X") + " " + ClassOf(h) + " | " + TitleOf(h); }
    public static string[] Tops() {
        var l = new List<string>();
        EnumWindows((h, x) => { if (IsWindowVisible(h)) { string c = ClassOf(h); string t = TitleOf(h); if (c == "mpv" || c == "WorkerW" || c == "Progman" || c == "Shell_TrayWnd" || c.StartsWith("WindowsForms10") || t.Contains("S2 Fullscreen")) l.Add(c + " | " + t); } return true; }, IntPtr.Zero);
        return l.ToArray();
    }
    public static void Tap(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(50); keybd_event(vk, 0, 2, UIntPtr.Zero); }
    public static void WinD() { keybd_event(0x5B, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(80); keybd_event(0x44, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(60); keybd_event(0x44, 0, 2, UIntPtr.Zero); System.Threading.Thread.Sleep(60); keybd_event(0x5B, 0, 2, UIntPtr.Zero); }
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
function ReadState {
    try { $p = Join-Path $outDir 'host-state\state.txt'; if (Test-Path $p) { $h=@{}; foreach($line in (Get-Content $p)){ $i=$line.IndexOf('='); if($i -gt 0){ $h[$line.Substring(0,$i)]=$line.Substring($i+1) } }; return $h } } catch {}; return $null
}
try {
    Get-Process OneDrive,SystemSettings,mpv,ThemePack.S2Host -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1200
    $hostExe = 'C:\ThemePack\s2\host\ThemePack.S2Host.exe'
    $args = @('--mpv','C:\ThemePack\s2\mpv.exe','--video','C:\ThemePack\s2\test-pattern.mp4','--state-dir',(Join-Path $outDir 'host-state'),'--watch-seconds','32','--recovered-hold-seconds','100')
    $hp = Start-Process -FilePath $hostExe -ArgumentList $args -PassThru
    L "host started pid=$($hp.Id)"
    $deadline=(Get-Date).AddSeconds(35); $st=$null
    while((Get-Date) -lt $deadline){ $st=ReadState; if($st -and $st['phase'] -eq 'playing'){ break }; Start-Sleep -Milliseconds 100 }
    if(-not $st -or $st['phase'] -ne 'playing'){ throw 'host did not reach playing' }
    Start-Sleep -Milliseconds 900
    L "playing fg=$([DeskSwitchNative]::Fg()) tops=$(([DeskSwitchNative]::Tops()) -join ' ; ') mpv=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count)"
    Shot '01-playing.png'
    [DeskSwitchNative]::WinD(); Start-Sleep -Milliseconds 2200
    L "after Win+D fg=$([DeskSwitchNative]::Fg()) tops=$(([DeskSwitchNative]::Tops()) -join ' ; ') mpv=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count)"
    Shot '02-after-wind.png'
    [DeskSwitchNative]::WinD(); Start-Sleep -Milliseconds 2200
    L "after Win+D again fg=$([DeskSwitchNative]::Fg()) tops=$(([DeskSwitchNative]::Tops()) -join ' ; ') mpv=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count)"
    Shot '03-after-wind-again.png'
    # A plain topmost fullscreen window (simulates fullscreen app covering the desktop).
    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'S2 Fullscreen Test'; $form.FormBorderStyle = 'None'; $form.WindowState = 'Maximized'; $form.TopMost = $true
    $form.BackColor = [System.Drawing.Color]::FromArgb(20, 40, 70)
    $lbl = New-Object System.Windows.Forms.Label; $lbl.Text = 'S2 fullscreen test window (topmost, covers desktop)'; $lbl.ForeColor = [System.Drawing.Color]::White; $lbl.Font = New-Object System.Drawing.Font('Segoe UI', 24); $lbl.Dock = 'Fill'; $lbl.TextAlign = 'MiddleCenter'
    $form.Controls.Add($lbl); $form.Show(); $form.Activate(); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 1600
    $cpu1 = (Get-Process mpv -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty CPU)
    L "fullscreen shown fg=$([DeskSwitchNative]::Fg()) tops=$(([DeskSwitchNative]::Tops()) -join ' ; ') mpvAlive=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count) mpvCpu=$cpu1"
    Shot '04-fullscreen-window.png'
    Start-Sleep -Seconds 2
    $cpu2 = (Get-Process mpv -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty CPU)
    L "fullscreen after 2s mpvCpu=$cpu2 (still running/decoding; host has no fullscreen pause policy yet)"
    Shot '05-fullscreen-later.png'
    $form.Close(); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 1600
    L "after fullscreen closed fg=$([DeskSwitchNative]::Fg()) tops=$(([DeskSwitchNative]::Tops()) -join ' ; ')"
    Shot '06-after-fullscreen.png'
    $hp.WaitForExit(30000) | Out-Null
    L "host exited=$($hp.HasExited) exitCode=$(if($hp.HasExited){$hp.ExitCode}else{'n/a'}) mpv=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count)"
    Start-Sleep -Milliseconds 700; Shot '07-after-stop.png'
    L "final tops=$(([DeskSwitchNative]::Tops()) -join ' ; ')"
} catch { L "ERROR: $($_.Exception.Message)"; L $_.ScriptStackTrace }
$log | Set-Content -LiteralPath (Join-Path $outDir 'desktop-switch-log.txt') -Encoding UTF8
$log
