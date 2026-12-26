$ErrorActionPreference='Continue'
$task='TP-S2-MpvRaiseProbe2'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\mpv-raise-probe.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 36
if (Test-Path 'C:\ThemePack\evidence\s2-attach-02\attach-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-attach-02\attach-log.txt' -Raw } else { 'no attach log' }
