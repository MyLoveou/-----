$ErrorActionPreference='Continue'
& schtasks.exe /query /tn 'TP-S1-NotepadHost' /v /fo list 2>&1 | Select-String -Pattern '状态|Status|上次运行|Last Run|上次结果|Last Result' | ForEach-Object { $_.Line.Trim() }
'--- evidence'; Get-ChildItem 'C:\ThemePack\evidence' -Directory -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name
'--- notepad procs'; Get-Process Notepad,WindowsNotepad -ErrorAction SilentlyContinue | Select-Object Name,Id,SessionId | Format-Table -AutoSize
