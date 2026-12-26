$ErrorActionPreference = 'Continue'
$task = 'TP-S1-Win32Host'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\hosts\host-win32-typing.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 24
if (Test-Path 'C:\ThemePack\evidence\s1-host-matrix-win32-01\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-host-matrix-win32-01\typing-log.txt' -Raw } else { 'no typing log' }
'--- files'; Get-ChildItem 'C:\ThemePack\evidence\s1-host-matrix-win32-01' -ErrorAction SilentlyContinue | Select-Object Name,Length
