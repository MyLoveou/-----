$ErrorActionPreference = 'Continue'
$task = 'TP-S1-Typing'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "C:\ThemePack\typing\typing.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1
& schtasks.exe /run /tn $task 2>&1
Start-Sleep -Seconds 28
'--- typing log'; if (Test-Path 'C:\ThemePack\evidence\s1-typing-raw\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-typing-raw\typing-log.txt' -Raw } else { 'no typing log yet' }
Get-ChildItem 'C:\ThemePack\evidence\s1-typing-raw' -ErrorAction SilentlyContinue | Select-Object Name,Length
