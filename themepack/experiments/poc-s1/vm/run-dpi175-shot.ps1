$ErrorActionPreference='Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence\s1-dpi-175-win32-01' | Out-Null
$task='TP-S1-DPI175Shot'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\dpi175-shot.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 10
if (Test-Path 'C:\ThemePack\evidence\s1-dpi-175-win32-01\desktop.txt') { Get-Content 'C:\ThemePack\evidence\s1-dpi-175-win32-01\desktop.txt' -Raw } else { 'no shot log' }
