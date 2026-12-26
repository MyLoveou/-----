$ErrorActionPreference = 'Continue'
$task = 'TP-S1-Probe'
$tr = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "C:\ThemePack\typing\probe.ps1"'
& schtasks.exe /create /tn $task /tr $tr /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1
& schtasks.exe /run /tn $task 2>&1
Start-Sleep -Seconds 10
'--- task info'; & schtasks.exe /query /tn $task /v /fo LIST 2>&1 | Select-String -Pattern 'Status|状态|Last Run|上次运行|结果' | Select-Object -First 10
'--- output'; if (Test-Path 'C:\ThemePack\evidence\s1-typing-probe\probe.txt') { Get-Content 'C:\ThemePack\evidence\s1-typing-probe\probe.txt' -Raw } else { 'no probe output yet' }
Get-ChildItem 'C:\ThemePack\evidence\s1-typing-probe' -ErrorAction SilentlyContinue | Select-Object Name,Length
