param(
    [string]$Out = "",
    [ValidateSet("host", "vm")][string]$Context = "host"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $root ".tools\dotnet\dotnet.exe"
if (-not (Test-Path -LiteralPath $dotnet)) {
    Write-Error "Local .NET 10 SDK not found at $dotnet. Install: powershell -File scripts\dotnet-install.ps1 -Channel 10.0 -InstallDir .tools\dotnet -NoPath (network required)."
    exit 2
}
if ([string]::IsNullOrWhiteSpace($Out)) {
    $Out = Join-Path $root ("experiments\poc-s0\evidence\local-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
}
$Out = [System.IO.Path]::GetFullPath($Out)
if (Test-Path -LiteralPath (Join-Path $Out "data-root")) {
    Write-Error "Evidence output already contains data-root: $Out . Choose a new -Out path."
    exit 2
}
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$ErrorActionPreference = "Continue"
$env:DOTNET_ROOT = Split-Path -Parent $dotnet
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
Set-Location -LiteralPath $root

$build = ""
try { $cv = Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion" -ErrorAction Stop; $build = "$($cv.CurrentBuild).$($cv.UBR)" } catch { }
$note = if ($Context -eq "vm") { "Hyper-V guest run; M0 S0 partial prototype only; NOT full M0/G1 evidence." } else { "Local sandbox S0 prototype evidence; NOT a VM run and NOT M0/G1 evidence." }
@(
    "runAt=$(Get-Date -Format o)"
    "runContext=$Context"
    "os=$([System.Environment]::OSVersion.VersionString)"
    "build=$build"
    "machine=$env:COMPUTERNAME"
    "dotnet=$(& $dotnet --version)"
    "sdkPinned=10.0.405"
    "note=$note"
) | Set-Content -LiteralPath (Join-Path $Out "environment.txt") -Encoding UTF8

& $dotnet build ThemePack.slnx -v:minimal 2>&1 | Tee-Object -FilePath (Join-Path $Out "build.txt")
if ($LASTEXITCODE -ne 0) { Write-Error "build failed"; exit 1 }

& $dotnet test "tests\ThemePack.S0.Tests\ThemePack.S0.Tests.csproj" --no-build --logger "trx;LogFileName=s0-tests.trx" --results-directory (Join-Path $Out "test-results") 2>&1 | Tee-Object -FilePath (Join-Path $Out "dotnet-test.txt")
$testExit = $LASTEXITCODE

& $dotnet run --project "src\ThemePack.S0Harness\ThemePack.S0Harness.csproj" --no-build -- --out $Out --context $Context 2>&1 | Tee-Object -FilePath (Join-Path $Out "harness.txt")
$harnessExit = $LASTEXITCODE

Write-Output "S0 run: build OK; tests exit=$testExit; harness exit=$harnessExit; evidence=$Out"
if ($testExit -ne 0 -or $harnessExit -ne 0) { exit 1 }
exit 0
