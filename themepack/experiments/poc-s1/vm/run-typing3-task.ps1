$ErrorActionPreference = 'Continue'
$task = 'TP-S1-Typing3'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\typing3.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1
& schtasks.exe /run /tn $task 2>&1
Start-Sleep -Seconds 24
'--- typing log'; if (Test-Path 'C:\ThemePack\evidence\s1-typing-raw3\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-typing-raw3\typing-log.txt' -Raw } else { 'no typing log yet' }
Get-ChildItem 'C:\ThemePack\evidence\s1-typing-raw3' -ErrorAction SilentlyContinue | Select-Object Name,Length
