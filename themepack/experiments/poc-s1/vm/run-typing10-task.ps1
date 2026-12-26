$ErrorActionPreference = 'Continue'
$task = 'TP-S1-CustomUI10'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\typing10-click.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 22
if (Test-Path 'C:\ThemePack\evidence\s1-custom-ui-02\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-custom-ui-02\typing-log.txt' -Raw } else { 'no typing log' }
