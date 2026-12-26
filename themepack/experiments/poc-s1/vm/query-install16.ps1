$ErrorActionPreference='Continue'
'installed=' + (Test-Path 'C:\Program Files\Rime\weasel-0.18.0')
if(Test-Path 'C:\Program Files\Rime\weasel-0.18.0'){ Get-ChildItem 'C:\Program Files\Rime\weasel-0.18.0' | Select-Object Name,Length | Format-Table -AutoSize }
'TSF=' + ((Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue).'(default)')
