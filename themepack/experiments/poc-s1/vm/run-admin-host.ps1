$ErrorActionPreference='Continue'
$task='TP-S1-AdminHost'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\hosts\host-win32-typing-elevated.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 24
if (Test-Path 'C:\ThemePack\evidence\s1-host-matrix-admin-01\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-host-matrix-admin-01\typing-log.txt' -Raw | Select-Object -First 1 } else { 'no typing log' }
