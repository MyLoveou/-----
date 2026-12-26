$ErrorActionPreference = 'Continue'
$task = 'TP-S1-Typing7'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\typing7.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 20
if (Test-Path 'C:\ThemePack\evidence\s1-typing-raw7\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-typing-raw7\typing-log.txt' -Raw } else { 'no log' }
Get-ChildItem 'C:\ThemePack\evidence\s1-typing-raw7' -ErrorAction SilentlyContinue | Select-Object Name,Length
