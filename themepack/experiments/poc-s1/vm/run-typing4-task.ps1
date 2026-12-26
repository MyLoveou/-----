$ErrorActionPreference = 'Continue'
$task = 'TP-S1-Typing4'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\typing4.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1
& schtasks.exe /run /tn $task 2>&1
Start-Sleep -Seconds 25
'--- typing log'; if (Test-Path 'C:\ThemePack\evidence\s1-typing-raw4\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-typing-raw4\typing-log.txt' -Raw } else { 'no typing log yet' }
Get-ChildItem 'C:\ThemePack\evidence\s1-typing-raw4' -ErrorAction SilentlyContinue | Select-Object Name,Length
