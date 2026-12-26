$ErrorActionPreference = 'Stop'
$guestRoot = 'C:\ThemePack\s1-preview'
$out = 'C:\ThemePack\evidence\s1-preview-vm-01'
if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
$matrix = Join-Path $guestRoot 'run-s1-matrix.ps1'
$exe = Join-Path $guestRoot 'ThemePack.InputPreview.exe'
$inputs = Join-Path $guestRoot 'inputs'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $matrix -ExePath $exe -InputsDir $inputs -OutDir $out -RunContext vm
$code = $LASTEXITCODE
$summary = Get-Content -LiteralPath (Join-Path $out 'summary.json') -Raw -Encoding UTF8 | ConvertFrom-Json
[pscustomobject]@{
    exitCode = $code
    evidence = $out
    status = $summary.status
    renders = @($summary.renders).Count
    checks = @($summary.checks).Count
    exeSha256 = $summary.exeSha256
    computer = $env:COMPUTERNAME
    build = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuild + '.' + (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').UBR
    time = (Get-Date -Format o)
}
if ($code -ne 0) { exit $code }
