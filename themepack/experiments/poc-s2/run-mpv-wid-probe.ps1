$ErrorActionPreference='Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence' | Out-Null
$task='TP-S2-MpvWidProbe'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\mpv-wid-probe.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 42
if (Test-Path 'C:\ThemePack\evidence\s2-wid-01\wid-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-wid-01\wid-log.txt' -Raw } else { 'no wid log' }
