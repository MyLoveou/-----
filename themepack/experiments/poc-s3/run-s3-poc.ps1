$ErrorActionPreference='Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence' | Out-Null
$task='TP-S3-Poc01'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s3\controller-s3.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 48
if (Test-Path 'C:\ThemePack\evidence\s3-poc-01\controller-s3-log.txt') { Get-Content 'C:\ThemePack\evidence\s3-poc-01\controller-s3-log.txt' -Raw } else { 'no s3 controller log'; Get-ChildItem 'C:\ThemePack\evidence\s3-poc-01' -ErrorAction SilentlyContinue | Select-Object Name,Length; if (Test-Path 'C:\ThemePack\evidence\s3-poc-01\s3-log.txt') { Get-Content 'C:\ThemePack\evidence\s3-poc-01\s3-log.txt' -Tail 30 } }
