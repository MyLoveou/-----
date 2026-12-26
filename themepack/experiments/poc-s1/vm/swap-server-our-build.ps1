$ErrorActionPreference = 'Continue'
$dir = 'C:\Program Files\Rime\weasel-0.18.0'
$exe = Join-Path $dir 'WeaselServer.exe'
$bak = Join-Path $dir 'WeaselServer.official.exe'
if (-not (Test-Path -LiteralPath $bak)) { Copy-Item -LiteralPath $exe -Destination $bak -Force }
'before sha=' + (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
Get-Process WeaselServer -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2
Copy-Item -LiteralPath 'C:\ThemePack\build-WeaselServer-raw-01.exe' -Destination $exe -Force
Start-Sleep -Milliseconds 500
Start-Process -FilePath $exe -WorkingDirectory $dir
Start-Sleep -Seconds 5
'after sha=' + (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
'official bak sha=' + (Get-FileHash -LiteralPath $bak -Algorithm SHA256).Hash
'--- processes'; Get-Process WeaselServer -ErrorAction SilentlyContinue | Select-Object Id,Path,StartTime | Format-Table -AutoSize
