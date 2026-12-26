$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$repo = 'C:\ThemePack\themepack'
$installDir = Join-Path $repo '.tools\dotnet'
$installScript = Join-Path $repo 'scripts\dotnet-install.ps1'
Get-Process dotnet,VBCSCompiler,MSBuild -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 800
if (Test-Path -LiteralPath $installDir) { Remove-Item -LiteralPath $installDir -Recurse -Force -ErrorAction Stop }; New-Item -ItemType Directory -Force -Path $installDir | Out-Null
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installScript -Version 10.0.405 -InstallDir $installDir -NoPath 2>&1 | Select-Object -Last 6 | ForEach-Object { Write-Output $_ }
& (Join-Path $installDir 'dotnet.exe') --list-sdks
