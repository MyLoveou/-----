$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s1-uninstall-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$log = New-Object System.Collections.Generic.List[string]
function L([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
function TsfPath { return (Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue).'(default)' }
try {
    $dir = 'C:\Program Files\Rime\weasel-0.18.0'
    L "before installed=$(Test-Path $dir) tsf=$(TsfPath) serverProcs=$((Get-Process WeaselServer -ErrorAction SilentlyContinue | Measure-Object).Count)"
    $uninst = Join-Path $dir 'uninstall.exe'
    if (-not (Test-Path -LiteralPath $uninst)) { throw 'uninstall.exe missing' }
    $p = Start-Process -FilePath $uninst -ArgumentList '/S' -PassThru
    L "started uninstaller pid=$($p.Id)"
    $deadline = (Get-Date).AddSeconds(40)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 700
        if (-not (Test-Path -LiteralPath $dir)) { break }
        if ($p.HasExited -and -not (Get-Process WeaselServer -ErrorAction SilentlyContinue)) { Start-Sleep -Milliseconds 700 }
    }
    if (-not $p.HasExited) { $p.WaitForExit(10000) | Out-Null }
    L "uninstaller exited=$($p.HasExited) exitCode=$(if($p.HasExited){$p.ExitCode}else{'n/a'})"
    Start-Sleep -Seconds 2
    L "after installed=$(Test-Path $dir) rimeDir=$(Test-Path 'C:\Program Files\Rime') tsf=$(TsfPath) serverProcs=$((Get-Process WeaselServer -ErrorAction SilentlyContinue | Measure-Object).Count)"
    L "deployerProcs=$((Get-Process WeaselDeployer -ErrorAction SilentlyContinue | Measure-Object).Count)"
    if (Test-Path $dir) { Get-ChildItem $dir | Select-Object -First 10 | ForEach-Object { L "remaining: $($_.Name)" } }
} catch { L "ERROR: $($_.Exception.Message)"; L $_.ScriptStackTrace }
$log | Set-Content -LiteralPath (Join-Path $outDir 'uninstall-log.txt') -Encoding UTF8
$log
