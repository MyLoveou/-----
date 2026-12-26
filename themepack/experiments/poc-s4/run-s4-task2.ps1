$ErrorActionPreference='Continue'
$task='TP-S4-Baseline02'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s4\run-s4-baseline.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 75
if (Test-Path 'C:\ThemePack\evidence\s4-baseline-02\controller-s4-log.txt') { Get-Content 'C:\ThemePack\evidence\s4-baseline-02\controller-s4-log.txt' -Raw } else { 'no s4 02 controller log'; Get-ChildItem 'C:\ThemePack\evidence\s4-baseline-02' -ErrorAction SilentlyContinue | Select-Object Name,Length }
