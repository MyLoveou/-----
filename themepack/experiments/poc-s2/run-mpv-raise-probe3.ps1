$ErrorActionPreference='Continue'
$task='TP-S2-MpvRaiseProbe3'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\mpv-raise-probe.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 32
if (Test-Path 'C:\ThemePack\evidence\s2-attach-03\attach-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-attach-03\attach-log.txt' -Raw } else { 'no attach log' }
