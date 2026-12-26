$ErrorActionPreference = 'Stop'
$repo = 'C:\ThemePack\themepack'
$out = 'C:\ThemePack\evidence\vm-03'
$env:DOTNET_ROOT = Join-Path $repo '.tools\dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
Set-Location -LiteralPath $repo
$console = 'C:\ThemePack\evidence\vm-run-console.txt'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'scripts\run-s0.ps1') -Out $out -Context vm 2>&1 | Tee-Object -FilePath $console
$code = $LASTEXITCODE
[pscustomobject]@{
    exitCode = $code
    evidence = $out
    consoleLog = $console
    computer = $env:COMPUTERNAME
    user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    build = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuild + '.' + (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').UBR
    time = (Get-Date -Format o)
}
if ($code -ne 0) { exit $code }
