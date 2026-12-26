$ErrorActionPreference='Continue'
$task='TP-S2-MpvWidIcons'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\mpv-wid-icons.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 28
if (Test-Path 'C:\ThemePack\evidence\s2-wid-02\icons-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-wid-02\icons-log.txt' -Raw } else { 'no icons log' }
