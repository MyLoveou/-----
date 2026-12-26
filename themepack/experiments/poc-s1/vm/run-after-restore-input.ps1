$ErrorActionPreference='Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence' | Out-Null
$task='TP-S1-AfterRestore'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\typing\typing13-after-restore.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 24
if (Test-Path 'C:\ThemePack\evidence\s1-restore-system-input-01\typing-log.txt') { Get-Content 'C:\ThemePack\evidence\s1-restore-system-input-01\typing-log.txt' -Raw } else { 'no typing log' }
