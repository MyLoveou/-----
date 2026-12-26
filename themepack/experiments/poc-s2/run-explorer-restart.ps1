$ErrorActionPreference='Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence' | Out-Null
$task='TP-S2-ExplorerRestart'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\explorer-restart-probe.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 46
if (Test-Path 'C:\ThemePack\evidence\s2-explorer-01\explorer-log.txt') { Get-Content 'C:\ThemePack\evidence\s2-explorer-01\explorer-log.txt' -Raw } else { 'no explorer log'; Get-ChildItem 'C:\ThemePack\evidence\s2-explorer-01' -ErrorAction SilentlyContinue | Select-Object Name,Length }
