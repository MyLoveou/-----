$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$repo = 'C:\ThemePack\themepack'
$installScript = Join-Path $repo 'scripts\dotnet-install.ps1'
$installDir = Join-Path $repo '.tools\dotnet'
if (-not (Test-Path -LiteralPath $installScript)) { throw "missing $installScript" }
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installScript -Version 10.0.405 -InstallDir $installDir -NoPath 2>&1 | ForEach-Object { Write-Output $_ }
$dotnet = Join-Path $installDir 'dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnet)) { throw 'dotnet.exe missing after install' }
$ver = & $dotnet --version 2>&1
[pscustomobject]@{
    installed = $true
    version = ($ver | Out-String).Trim()
    path = $dotnet
    time = (Get-Date -Format o)
}
