$ErrorActionPreference = 'Continue'
$task = 'TP-S1-DPIProbe'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\probe-dpi-session.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 10
if (Test-Path 'C:\ThemePack\evidence\s1-dpi-probe-after.txt') { Get-Content 'C:\ThemePack\evidence\s1-dpi-probe-after.txt' -Raw } else { 'no probe log' }
