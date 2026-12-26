$ErrorActionPreference='Continue'
$task='TP-S1-NotepadHost2'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\hosts\run-notepad-wrapper.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 32
if (Test-Path 'C:\ThemePack\evidence\notepad-wrapper.log') { Get-Content 'C:\ThemePack\evidence\notepad-wrapper.log' -Raw } else { 'no wrapper log' }
if (Test-Path 'C:\ThemePack\evidence\s1-host-matrix-notepad-01\typing-log.txt') { '--- typing log'; Get-Content 'C:\ThemePack\evidence\s1-host-matrix-notepad-01\typing-log.txt' -Raw }
