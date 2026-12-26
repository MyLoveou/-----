$ErrorActionPreference='Continue'
Get-Process | Where-Object { $_.Name -match 'notepad|ApplicationFrameHost|Weasel' } | Select-Object Name,Id,SessionId,MainWindowTitle,MainWindowHandle,Path | Format-Table -AutoSize
'--- notepad exe'; Get-Item 'C:\Windows\System32\notepad.exe' -ErrorAction SilentlyContinue | Select-Object FullName,Length,LinkType,Target
'--- appdata local'; Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WindowsApps" -Filter 'notepad*' -ErrorAction SilentlyContinue | Select-Object Name
