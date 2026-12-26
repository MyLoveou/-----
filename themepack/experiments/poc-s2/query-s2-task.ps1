$ErrorActionPreference='Continue'
& schtasks.exe /query /tn 'TP-S2-MpvRaiseProbe' /v /fo list 2>&1 | Select-String -Pattern '状态|Status|上次运行|Last Run|上次结果|Last Result|要运行的任务|Task To Run' | ForEach-Object { $_.Line.Trim() }
'--- dirs'; Get-ChildItem 'C:\ThemePack\evidence' -ErrorAction SilentlyContinue | Select-Object Name,Length | Format-Table -AutoSize
'--- mpv'; Get-Process mpv -ErrorAction SilentlyContinue | Select-Object Id,MainWindowTitle | Format-Table -AutoSize
