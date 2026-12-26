$ErrorActionPreference='Continue'
$task='TP-S1-DPI150Shot'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\dpi150-shot.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 8
if (Test-Path 'C:\ThemePack\evidence\s1-dpi-150-desktop.txt') { Get-Content 'C:\ThemePack\evidence\s1-dpi-150-desktop.txt' -Raw } else { 'no shot log' }
