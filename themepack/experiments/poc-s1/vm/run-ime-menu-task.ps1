$ErrorActionPreference = 'Continue'
$task = 'TP-S1-ImeMenu'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\ime-menu.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1
Start-Sleep -Seconds 12
if (Test-Path 'C:\ThemePack\evidence\s1-ime-menu\log.txt') { Get-Content 'C:\ThemePack\evidence\s1-ime-menu\log.txt' -Raw } else { 'no log' }
