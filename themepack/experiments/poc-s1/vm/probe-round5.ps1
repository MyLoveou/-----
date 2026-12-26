$ErrorActionPreference='Continue'
'--- evidence dirs'; Get-ChildItem 'C:\ThemePack\evidence' -Directory -ErrorAction SilentlyContinue | Select-Object Name
'--- select log'; Get-ChildItem 'C:\ThemePack\evidence\s1-select-weasel-ui-04' -ErrorAction SilentlyContinue | Select-Object Name,Length
'--- task'; & schtasks.exe /query /tn 'TP-S1-Round5-Select' /v /fo list 2>&1 | Select-String -Pattern 'Status|状态|Last Run|上次运行|Last Result|上次结果|Task To Run|要运行的任务' | Select-Object -First 12 | ForEach-Object { $_.Line.Trim() }
'--- procs'; Get-Process WeaselServer,powershell,OneDrive -ErrorAction SilentlyContinue | Select-Object Name,Id,SessionId,MainWindowTitle | Format-Table -AutoSize
'--- sessions'; query session 2>&1
