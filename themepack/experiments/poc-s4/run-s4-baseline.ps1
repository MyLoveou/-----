$ErrorActionPreference = 'Continue'
$out = 'C:\ThemePack\evidence\s4-baseline-03'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$m = 'C:\ThemePack\s4\ThemePack.S4Metrics.exe'
$log = Join-Path $out 'controller-s4-log.txt'
Remove-Item -LiteralPath $log -ErrorAction SilentlyContinue
function L([string]$s) { Add-Content -LiteralPath $log -Value "$(Get-Date -Format o) $s" -Encoding UTF8 }
try {
    Get-Process OneDrive,SystemSettings,mpv,ThemePack.S2Host,ThemePack.Supervisor,ThemePack.S4Metrics -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    L '=== snapshot idle ==='
    & $m snapshot --out $out --label idle --samples 3 --interval-ms 1000 *>> $log
    L "snapshot exit=$LASTEXITCODE"
    foreach ($n in @(1,2,4)) {
        L "=== echo workers=$n ==="
        & $m echo --out $out --label "e$n" --workers $n --rounds 50 *>> $log
        L "echo$n exit=$LASTEXITCODE"
    }
    L '=== spawn s2-host (host+mpv) ==='
    $a = @('spawn','--out',$out,'--name','s2-host','--exe','C:\ThemePack\s2\host\ThemePack.S2Host.exe',
        '--arg','--mpv','--arg','C:\ThemePack\s2\mpv.exe','--arg','--video','--arg','C:\ThemePack\s2\test-pattern.mp4',
        '--arg','--state-dir','--arg',(Join-Path $out 's2-host-state'),
        '--arg','--watch-seconds','--arg','40','--arg','--recovered-hold-seconds','--arg','100',
        '--duration-ms','20000','--interval-ms','1000')
    & $m @a *>> $log
    L "spawn s2-host exit=$LASTEXITCODE"
    L '=== spawn supervisor-idle ==='
    $b = @('spawn','--out',$out,'--name','supervisor-idle','--exe','C:\ThemePack\s4\ThemePack.Supervisor.exe',
        '--arg','--data-root','--arg',(Join-Path $out 'supervisor-data'),'--duration-ms','7000','--interval-ms','1000')
    & $m @b *>> $log
    L "spawn supervisor exit=$LASTEXITCODE"
    Start-Sleep -Milliseconds 500
    $left = @(Get-Process mpv,ThemePack.S2Host,ThemePack.Supervisor,ThemePack.S4Metrics -ErrorAction SilentlyContinue)
    L "leftover processes=$($left.Count) names=$((($left | ForEach-Object ProcessName) -join ','))"
    L '=== files ==='
    Get-ChildItem $out -File | ForEach-Object { L "$($_.Name) $($_.Length)" }
} catch { L "ERROR: $($_.Exception.Message)"; L $_.ScriptStackTrace }
