$ErrorActionPreference='Continue'
'installed=' + (Test-Path 'C:\Program Files\Rime\weasel-0.18.0')
'TSF=' + ((Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue).'(default)')
