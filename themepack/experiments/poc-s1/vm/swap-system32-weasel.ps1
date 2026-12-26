$ErrorActionPreference = 'Continue'
$dll = 'C:\Windows\System32\weasel.dll'
$bak = 'C:\Windows\System32\weasel.official.dll'
if (-not (Test-Path -LiteralPath $bak)) { Copy-Item -LiteralPath $dll -Destination $bak -Force }
Copy-Item -LiteralPath 'C:\ThemePack\build-weaselx64.dll' -Destination $dll -Force
'installed system32 weasel.dll sha256: ' + (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
'official system32 weasel.dll sha256: ' + (Get-FileHash -LiteralPath $bak -Algorithm SHA256).Hash
Get-Process S1TestHost -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
