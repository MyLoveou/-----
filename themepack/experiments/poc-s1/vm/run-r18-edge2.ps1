$ErrorActionPreference='Continue'
$task='TP-S1-R18-Edge2'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\hosts\edge-typing-02.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 42
if (Test-Path 'C:\ThemePack\evidence\s1-host-matrix-edge-02\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-host-matrix-edge-02\typing-log.txt' -Raw } else { 'no edge2 log'; Get-ChildItem 'C:\ThemePack\evidence\s1-host-matrix-edge-02' -ErrorAction SilentlyContinue | Select-Object Name,Length }
