$ErrorActionPreference = 'Continue'
$key = 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32'
$old = (Get-ItemProperty -LiteralPath $key).'(default)'
$old | Set-Content -LiteralPath 'C:\ThemePack\evidence\tsf-inproc-old-custom-ui.txt' -Encoding UTF8
'old=' + $old
'custom dll exists=' + (Test-Path -LiteralPath 'C:\ThemePack\build-weaselx64-custom-ui-01.dll')
Set-ItemProperty -LiteralPath $key -Name '(default)' -Value 'C:\ThemePack\build-weaselx64-custom-ui-01.dll'
'new=' + (Get-ItemProperty -LiteralPath $key).'(default)'
'custom sha=' + (Get-FileHash -LiteralPath 'C:\ThemePack\build-weaselx64-custom-ui-01.dll' -Algorithm SHA256).Hash
