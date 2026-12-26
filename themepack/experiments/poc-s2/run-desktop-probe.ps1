$ErrorActionPreference='Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence' | Out-Null
$task='TP-S2-DesktopProbe'
$tr='powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "C:\ThemePack\s2\desktop-probe.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn $task 2>&1 | Out-Null
Start-Sleep -Seconds 12
if (Test-Path 'C:\ThemePack\evidence\s2-desktop-probe-01\desktop-tree.txt') { Get-Content 'C:\ThemePack\evidence\s2-desktop-probe-01\desktop-tree.txt' -Raw } else { 'no probe output' }
