$ErrorActionPreference='Continue'
'--- WeaselServer process'; Get-Process WeaselServer -ErrorAction SilentlyContinue | Select-Object Id,Path,StartTime | Format-Table -AutoSize
'--- installed server hash'; Get-FileHash 'C:\Program Files\Rime\weasel-0.18.0\WeaselServer.exe' -Algorithm SHA256 | Select-Object Hash | Format-List
'--- official backup hash'; Get-FileHash 'C:\Program Files\Rime\weasel-0.18.0\WeaselServer.official.exe' -Algorithm SHA256 | Select-Object Hash | Format-List
'--- tsf inproc'; (Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32').'(default)'
'--- custom ui log dirs'; Get-ChildItem 'C:\ThemePack\evidence' -Directory -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name
