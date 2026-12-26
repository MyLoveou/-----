$ErrorActionPreference='Continue'
Get-Process | Where-Object { $_.Name -match 'weasel|setup|install|cmd' } | Select-Object Name,Id,MainWindowTitle,Path | Format-Table -AutoSize
'--- reg'; Get-ItemProperty 'HKLM:\Software\Rime\Weasel' -ErrorAction SilentlyContinue | Select-Object InstallDir,RimeUserDir | Format-List
'--- files'; Get-ChildItem 'C:\Program Files\Rime' -ErrorAction SilentlyContinue | Select-Object Name
'--- log?'; Get-ChildItem 'C:\Program Files\Rime' -Recurse -Depth 3 -Filter '*.log' -ErrorAction SilentlyContinue | Select-Object FullName,Length
