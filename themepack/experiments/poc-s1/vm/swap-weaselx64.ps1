$ErrorActionPreference = 'Continue'
$dir = 'C:\Program Files\Rime\weasel-0.18.0'
$dll = Join-Path $dir 'weaselx64.dll'
$bak = Join-Path $dir 'weaselx64.official.dll'
if (-not (Test-Path $bak)) { Copy-Item -LiteralPath $dll -Destination $bak -Force }
Copy-Item -LiteralPath 'C:\ThemePack\build-weaselx64.dll' -Destination $dll -Force
'installed sha256: ' + (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
'official sha256: ' + (Get-FileHash -LiteralPath $bak -Algorithm SHA256).Hash
'--- TSF registered?'; Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue | Select-Object '(default)' | Format-List
'--- WeaselServer'; Get-Process WeaselServer -ErrorAction SilentlyContinue | Select-Object Id,Path
