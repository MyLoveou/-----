$ErrorActionPreference='Continue'
'weaselDir=' + (Test-Path 'C:\Program Files\Rime\weasel-0.18.0')
'rimeDir=' + (Test-Path 'C:\Program Files\Rime')
if(Test-Path 'C:\Program Files\Rime'){ Get-ChildItem 'C:\Program Files\Rime' -Recurse -Depth 2 -ErrorAction SilentlyContinue | Select-Object -First 20 | ForEach-Object { $_.FullName } }
'TSF=' + ((Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue).'(default)')
'TSF64=' + ((Get-ItemProperty 'HKLM:\SOFTWARE\Classes\WOW6432Node\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue).'(default)')
'WeaselProcs=' + ((Get-Process WeaselServer,WeaselDeployer -ErrorAction SilentlyContinue | Measure-Object).Count)
'Uninstall keys:'; Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall','HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall' -ErrorAction SilentlyContinue | Where-Object { $_.GetValue('DisplayName') -match 'Weasel|小狼毫' } | ForEach-Object { $_.GetValue('DisplayName') }
