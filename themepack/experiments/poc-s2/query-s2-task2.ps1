$ErrorActionPreference='Continue'
'--- dir'; Get-ChildItem 'C:\ThemePack\evidence\s2-attach-01' -ErrorAction SilentlyContinue | Select-Object Name,Length | Format-Table -AutoSize
'--- session procs'; Get-Process powershell,mpv -ErrorAction SilentlyContinue | Select-Object Name,Id,SessionId,StartTime,MainWindowTitle | Format-Table -AutoSize
'--- task result'; & schtasks.exe /query /tn 'TP-S2-MpvRaiseProbe' /v /fo list 2>&1 | Select-String -Pattern '上次运行|上次结果|状态' | ForEach-Object { $_.Line.Trim() }
