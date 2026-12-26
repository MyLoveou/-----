$ErrorActionPreference = 'Continue'
$key = 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32'
$old = (Get-ItemProperty -LiteralPath $key).'(default)'
$old | Set-Content -LiteralPath 'C:\ThemePack\evidence\tsf-inproc-old.txt' -Encoding UTF8
'old=' + $old
'our dll exists=' + (Test-Path -LiteralPath 'C:\ThemePack\build-weaselx64.dll')
Set-ItemProperty -LiteralPath $key -Name '(default)' -Value 'C:\ThemePack\build-weaselx64.dll'
'new=' + (Get-ItemProperty -LiteralPath $key).'(default)'
'our sha=' + (Get-FileHash -LiteralPath 'C:\ThemePack\build-weaselx64.dll' -Algorithm SHA256).Hash
