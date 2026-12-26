$ErrorActionPreference='Continue'
$task='TP-S1-R16-TypeAfterCN'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\typing18-after-uninstall-cn.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 26
if (Test-Path 'C:\ThemePack\evidence\s1-after-uninstall-cn-01\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-after-uninstall-cn-01\typing-log.txt' -Raw } else { 'no typing18 log' }
