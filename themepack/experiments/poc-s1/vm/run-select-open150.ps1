$ErrorActionPreference='Continue'
$task='TP-S1-SelectOpen150'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\select-weasel6-open.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 10
if (Test-Path 'C:\ThemePack\evidence\s1-dpi-150-win32-01\01-menu.png') { 'menu shot ok' } else { 'no menu shot' }
