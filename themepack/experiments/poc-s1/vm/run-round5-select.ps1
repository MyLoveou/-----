$ErrorActionPreference = 'Continue'
$task = 'TP-S1-Round5-Select'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\select-weasel4.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 16
if (Test-Path 'C:\ThemePack\evidence\s1-select-weasel-ui-04\log.txt') { Get-Content 'C:\ThemePack\evidence\s1-select-weasel-ui-04\log.txt' -Raw } else { 'no select log' }
