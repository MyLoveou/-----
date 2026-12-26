$ErrorActionPreference = 'Continue'
$task = 'TP-S1-SetDPIReg150'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\setdpi-registry-150.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 20
if (Test-Path 'C:\ThemePack\evidence\s1-dpi-registry-setup.txt') { Get-Content 'C:\ThemePack\evidence\s1-dpi-registry-setup.txt' -Raw } else { 'no setup log' }
