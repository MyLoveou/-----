$ErrorActionPreference='Continue'
Get-ChildItem 'C:\ThemePack\evidence\s2-wid-01' -ErrorAction SilentlyContinue | Select-Object Name,Length | Format-Table -AutoSize
'--- mpv'; Get-Process mpv -ErrorAction SilentlyContinue | Select-Object Id,MainWindowTitle | Format-Table -AutoSize
'--- task'; & schtasks.exe /query /tn 'TP-S2-MpvWidProbe' /v /fo list 2>&1 | Select-String -Pattern '上次运行|上次结果|状态' | ForEach-Object { $_.Line.Trim() }
