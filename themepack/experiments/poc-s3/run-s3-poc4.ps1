$ErrorActionPreference='Continue'
$task='TP-S3-Poc04'
$tr='powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s3\controller-s3.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 50
if (Test-Path 'C:\ThemePack\evidence\s3-poc-04\controller-s3-log.txt') { Get-Content 'C:\ThemePack\evidence\s3-poc-04\controller-s3-log.txt' -Raw } else { 'no s3 04 controller log'; Get-ChildItem 'C:\ThemePack\evidence\s3-poc-04' -ErrorAction SilentlyContinue | Select-Object Name,Length }
