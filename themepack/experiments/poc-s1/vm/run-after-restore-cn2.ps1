$ErrorActionPreference='Continue'
$task='TP-S1-AfterRestoreCN2'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\typing15-after-restore-cn.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 26
if (Test-Path 'C:\ThemePack\evidence\s1-restore-system-input-03\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-restore-system-input-03\typing-log.txt' -Raw } else { 'no typing log' }
