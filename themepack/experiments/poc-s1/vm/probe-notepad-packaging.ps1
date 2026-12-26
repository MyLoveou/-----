$ErrorActionPreference='Continue'
'--- notepad exe'; Get-Command notepad.exe -ErrorAction SilentlyContinue | Select-Object Source,Version | Format-List
'--- appx notepad'; Get-AppxPackage -Name '*Notepad*' -ErrorAction SilentlyContinue | Select-Object Name,PackageFullName,InstallLocation,Version | Format-List
'--- windows notepad path'; Get-ChildItem 'C:\Program Files\WindowsApps' -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match 'Notepad' } | Select-Object -First 3 Name
'--- notepad process paths'; Get-Process Notepad,WindowsNotepad -ErrorAction SilentlyContinue | Select-Object Name,Id,Path | Format-List
