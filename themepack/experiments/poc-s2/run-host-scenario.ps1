$ErrorActionPreference='Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence' | Out-Null
$task='TP-S2-HostScenario01'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\controller-host.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 38
if (Test-Path 'C:\ThemePack\evidence\s2-host-01\controller-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-host-01\controller-log.txt' -Raw } else { 'no controller log'; Get-ChildItem 'C:\ThemePack\evidence\s2-host-01' -ErrorAction SilentlyContinue | Select-Object Name,Length }
'--- host log'; if (Test-Path 'C:\ThemePack\evidence\s2-host-01\host-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-host-01\host-log.txt' -Raw | Select-Object -First 1 }
'--- state'; if (Test-Path 'C:\ThemePack\evidence\s2-host-01\state.txt') { Get-Content 'C:\ThemePack\evidence\s2-host-01\state.txt' -Raw }
