$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-fullscreen-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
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
function WaitPhase([string]$phase, [int]$timeoutMs = 6000) {
    $deadline=(Get-Date).AddMilliseconds($timeoutMs)
    while((Get-Date) -lt $deadline){ $s=ReadState; if($s -and $s['phase'] -eq $phase){ return $s }; Start-Sleep -Milliseconds 80 }
    return $null
}
function MpvCpu { $p=Get-Process mpv -ErrorAction SilentlyContinue | Select-Object -First 1; if($p){ return [double]$p.CPU } else { return -1 } }
try {
    Get-Process OneDrive,SystemSettings,mpv,ThemePack.S2Host -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1200
    $hostExe = 'C:\ThemePack\s2\host\ThemePack.S2Host.exe'
    $args = @('--mpv','C:\ThemePack\s2\mpv.exe','--video','C:\ThemePack\s2\test-pattern.mp4','--state-dir',(Join-Path $outDir 'host-state'),'--watch-seconds','28','--recovered-hold-seconds','100')
    $hp = Start-Process -FilePath $hostExe -ArgumentList $args -PassThru
    L "host started pid=$($hp.Id)"
    $st = WaitPhase 'playing' 30000
    if(-not $st){ throw 'host did not reach playing' }
    Start-Sleep -Milliseconds 1000
    $cpuPlay1 = MpvCpu; Start-Sleep -Seconds 2; $cpuPlay2 = MpvCpu
    L "playing mpvCpu=$cpuPlay1 -> $cpuPlay2 (delta=$([math]::Round($cpuPlay2-$cpuPlay1,3)))"
    Shot '01-playing.png'
    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'S2 Fullscreen Pause Test'; $form.FormBorderStyle = 'None'; $form.WindowState = 'Maximized'; $form.TopMost = $true
    $form.BackColor = [System.Drawing.Color]::FromArgb(20, 40, 70)
    $lbl = New-Object System.Windows.Forms.Label; $lbl.Text = 'S2 fullscreen test window (topmost)'; $lbl.ForeColor = [System.Drawing.Color]::White; $lbl.Font = New-Object System.Drawing.Font('Segoe UI', 24); $lbl.Dock = 'Fill'; $lbl.TextAlign = 'MiddleCenter'
    $form.Controls.Add($lbl); $form.Show(); $form.Activate(); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 1200
    $st = WaitPhase 'fullscreen-paused' 5000
    if(-not $st){ L 'WARN: host did not report fullscreen-paused'; } else { L "state phase=fullscreen-paused time_pos=$($st['time_pos'])" }
    Start-Sleep -Milliseconds 500
    $cpuPause1 = MpvCpu; Shot '02-fullscreen-paused.png'; Start-Sleep -Seconds 2; $cpuPause2 = MpvCpu
    L "paused-by-fullscreen mpvCpu=$cpuPause1 -> $cpuPause2 (delta=$([math]::Round($cpuPause2-$cpuPause1,3)))"
    $form.Close(); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 1000
    $st = WaitPhase 'playing' 5000
    if(-not $st){ L 'WARN: host did not return to playing'; } else { L "state phase=playing time_pos=$($st['time_pos'])" }
    Start-Sleep -Milliseconds 500
    $cpuResume1 = MpvCpu; Shot '03-after-fullscreen-closed.png'; Start-Sleep -Seconds 2; $cpuResume2 = MpvCpu
    L "resumed-by-fullscreen-close mpvCpu=$cpuResume1 -> $cpuResume2 (delta=$([math]::Round($cpuResume2-$cpuResume1,3)))"
    Shot '04-resumed-later.png'
    $hp.WaitForExit(25000) | Out-Null
    L "host exited=$($hp.HasExited) exitCode=$(if($hp.HasExited){$hp.ExitCode}else{'n/a'}) mpv=$((Get-Process mpv -ErrorAction SilentlyContinue | Measure-Object).Count)"
    Start-Sleep -Milliseconds 700; Shot '05-after-stop.png'
    if (Test-Path (Join-Path $outDir 'host-state\host-log.txt')) { L 'host-log fullscreen lines:'; Get-Content (Join-Path $outDir 'host-state\host-log.txt') | Where-Object { $_ -match 'fullscreen|phase=playing launch|phase=stopped' } | ForEach-Object { L "  $_" } }
} catch { L "ERROR: $($_.Exception.Message)"; L $_.ScriptStackTrace }
$log | Set-Content -LiteralPath (Join-Path $outDir 'fullscreen-log.txt') -Encoding UTF8
$log
