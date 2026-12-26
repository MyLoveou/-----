$ErrorActionPreference='Continue'
$task='TP-S2-StaticFallback'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\controller-static.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 50
if (Test-Path 'C:\ThemePack\evidence\s2-static-01\controller-static-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-static-01\controller-static-log.txt' -Raw } else { 'no static controller log'; Get-ChildItem 'C:\ThemePack\evidence\s2-static-01' -ErrorAction SilentlyContinue | Select-Object Name,Length }
'--- static log'; if (Test-Path 'C:\ThemePack\evidence\s2-static-01\static-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-static-01\static-log.txt' -Raw }
'--- baseline'; if (Test-Path 'C:\ThemePack\evidence\s2-static-01\static-baseline.json') { Get-Content 'C:\ThemePack\evidence\s2-static-01\static-baseline.json' -Raw }
