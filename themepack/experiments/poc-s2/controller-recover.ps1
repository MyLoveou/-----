$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-recover-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class RecCtrlNative {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Fg() { return ClassOf(GetForegroundWindow()) + " | " + TitleOf(GetForegroundWindow()); }
    public static string[] Tops() {
        var l = new List<string>();
        EnumWindows((h, x) => { if (IsWindowVisible(h)) { string c = ClassOf(h); if (c == "mpv" || c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") l.Add(c + " | " + TitleOf(h)); } return true; }, IntPtr.Zero);
        return l.ToArray();
    }
    public static string ProgmanInfo() {
        IntPtr fg = GetForegroundWindow();
        return "fg=" + ClassOf(fg) + "|" + TitleOf(fg) + " tops=" + string.Join(" ; ", Tops());
    }
}
"@
[RecCtrlNative]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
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
    try {
        $p = Join-Path $outDir 'state.txt'
        if (-not (Test-Path -LiteralPath $p)) { return $null }
        $h = @{}
        foreach ($line in (Get-Content -LiteralPath $p -ErrorAction Stop)) { $i = $line.IndexOf('='); if ($i -gt 0) { $h[$line.Substring(0, $i)] = $line.Substring($i + 1) } }
        return $h
    } catch { return $null }
}
try {
    Get-Process mpv,OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1200
    foreach ($n in @('host-log.txt','state.txt','state.tmp')) { $p = Join-Path $outDir $n; if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force } }
    $hostExe = 'C:\ThemePack\s2\host\ThemePack.S2Host.exe'
    $hostArgs = @('--mpv','C:\ThemePack\s2\mpv.exe','--video','C:\ThemePack\s2\test-pattern.mp4','--state-dir',$outDir,'--watch-seconds','28','--recovered-hold-seconds','5')
    $hp = Start-Process -FilePath $hostExe -ArgumentList $hostArgs -PassThru
    L "host started pid=$($hp.Id) watch=28s"
    $seen = @{}; $killed = $false; $deadline = (Get-Date).AddSeconds(55)
    while ((Get-Date) -lt $deadline) {
        $st = ReadState
        if ($st -and $st.ContainsKey('phase')) {
            $phase = $st['phase']
            if (-not $seen.ContainsKey($phase)) {
                $seen[$phase] = $true
                L "phase=$phase time_pos=$($st['time_pos']) mpv=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count) $([RecCtrlNative]::ProgmanInfo())"
                switch ($phase) {
                    'playing' {
                        Start-Sleep -Milliseconds 700
                        Shot '01-playing-before.png'
                        $oldExplorer = @(Get-Process explorer -ErrorAction SilentlyContinue | ForEach-Object Id)
                        L "killing explorer pids=$($oldExplorer -join ',')"
                        Get-Process explorer -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
                        $killed = $true
                        $expDeadline = (Get-Date).AddSeconds(12)
                        while ((Get-Date) -lt $expDeadline) {
                            Start-Sleep -Milliseconds 300
                            $now = @(Get-Process explorer -ErrorAction SilentlyContinue | ForEach-Object Id)
                            if ($now.Count -gt 0 -and (Compare-Object $oldExplorer $now -ErrorAction SilentlyContinue)) { L "new explorer pids=$($now -join ',')"; break }
                        }
                        Start-Sleep -Milliseconds 1200
                        L "after-explorer-restart mpv=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count) $([RecCtrlNative]::ProgmanInfo())"
                        Shot '02-after-explorer-restart.png'
                    }
                    'recovering' { Start-Sleep -Milliseconds 400; Shot '03-recovering.png' }
                    'recovered' {
                        Start-Sleep -Milliseconds 900
                        L "recovered-now mpv=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count) $([RecCtrlNative]::ProgmanInfo())"
                        Shot '04-recovered.png'
                        Start-Sleep -Milliseconds 1400
                        Shot '05-recovered-later.png'
                    }
                    'stopped' { Start-Sleep -Milliseconds 800; Shot '06-stopped.png' }
                    'error' { Shot '06-error.png' }
                }
            }
            if ($phase -eq 'stopped' -or $phase -eq 'error') { break }
        }
        if ($hp.HasExited -and $seen.ContainsKey('stopped')) { break }
        Start-Sleep -Milliseconds 70
    }
    if (-not $hp.HasExited) { $hp.WaitForExit(8000) | Out-Null }
    L "host exited=$($hp.HasExited) exitCode=$(if ($hp.HasExited) { $hp.ExitCode } else { 'n/a' })"
    Start-Sleep -Milliseconds 500
    L "mpv procs after=$(Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object | Select-Object -ExpandProperty Count) $([RecCtrlNative]::ProgmanInfo())"
    if (-not (Test-Path (Join-Path $outDir '06-stopped.png'))) { Shot '06-stopped.png' }
} catch { L "ERROR: $($_.Exception.Message)"; L $_.ScriptStackTrace }
$log | Set-Content -LiteralPath (Join-Path $outDir 'controller-recover-log.txt') -Encoding UTF8
$log
