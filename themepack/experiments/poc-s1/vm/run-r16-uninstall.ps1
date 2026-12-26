$ErrorActionPreference='Continue'
$task='TP-S1-R16-Uninstall'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\uninstall-weasel.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 22
'--- uninstall log'; if (Test-Path 'C:\ThemePack\evidence\s1-uninstall-01\uninstall-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-uninstall-01\uninstall-log.txt' -Raw } else { 'no uninstall log' }
$task2='TP-S1-R16-TypeAfter'
$tr2='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\typing17-after-uninstall.ps1"'
& schtasks.exe /create /tn $task2 /tr $tr2 /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task2 2>&1 | Out-Null
Start-Sleep -Seconds 24
'--- after-uninstall typing log'; if (Test-Path 'C:\ThemePack\evidence\s1-after-uninstall-01\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-after-uninstall-01\typing-log.txt' -Raw } else { 'no typing17 log'; Get-ChildItem 'C:\ThemePack\evidence\s1-after-uninstall-01' -ErrorAction SilentlyContinue | Select-Object Name,Length }
