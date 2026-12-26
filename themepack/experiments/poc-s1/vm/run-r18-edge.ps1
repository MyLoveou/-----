$ErrorActionPreference='Continue'
$task='TP-S1-R18-Select'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\select-weasel8.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 16
$task2='TP-S1-R18-Edge'
$tr2='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\hosts\edge-typing.ps1"'
& schtasks.exe /create /tn $task2 /tr $tr2 /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task2 2>&1 | Out-Null
Start-Sleep -Seconds 42
if (Test-Path 'C:\ThemePack\evidence\s1-host-matrix-edge-01\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-host-matrix-edge-01\typing-log.txt' -Raw } else { 'no edge log'; Get-ChildItem 'C:\ThemePack\evidence\s1-host-matrix-edge-01' -ErrorAction SilentlyContinue | Select-Object Name,Length }
