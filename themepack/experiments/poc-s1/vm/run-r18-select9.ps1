$ErrorActionPreference='Continue'
$task='TP-S1-R18-Select9'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\select-weasel9.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 15
if (Test-Path 'C:\ThemePack\evidence\s1-select-weasel-ui-09\log.txt') { Get-Content 'C:\ThemePack\evidence\s1-select-weasel-ui-09\log.txt' -Raw } else { 'no select9 log' }
