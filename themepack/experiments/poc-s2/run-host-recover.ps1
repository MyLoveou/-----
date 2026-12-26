$ErrorActionPreference='Continue'
$task='TP-S2-HostRecover'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\controller-recover.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 55
if (Test-Path 'C:\ThemePack\evidence\s2-recover-01\controller-recover-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-recover-01\controller-recover-log.txt' -Raw } else { 'no recover controller log'; Get-ChildItem 'C:\ThemePack\evidence\s2-recover-01' -ErrorAction SilentlyContinue | Select-Object Name,Length }
'--- host log'; if (Test-Path 'C:\ThemePack\evidence\s2-recover-01\host-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-recover-01\host-log.txt' -Raw | Select-Object -First 1 }
