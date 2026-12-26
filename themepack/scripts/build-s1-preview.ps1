param(
    [string]$OutDir = ""
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root "src\ThemePack.InputPreview"
if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $root "artifacts\s1-preview" }
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$vcvars = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
if (-not (Test-Path -LiteralPath $vcvars)) { throw "vcvars64.bat not found at $vcvars (VS 2022 Build Tools required for this S1 preview spike)" }

# cl.exe is unreliable with non-ASCII paths: always copy the source tree to an ASCII build root first.
# If OutDir is ASCII we build directly in it (obj/, src/ and the exe stay under OutDir);
# otherwise stage under TEMP (or C:\ThemePackBuild) and copy the exe back into OutDir.
$asciiPattern = '[^\x00-\x7F]'
if ($OutDir -notmatch $asciiPattern) {
    $buildRoot = $OutDir
} else {
    $buildRoot = Join-Path $env:TEMP "themepack-s1-preview-build"
    if ($buildRoot -match $asciiPattern) { $buildRoot = "C:\ThemePackBuild\s1-preview-build" }
    New-Item -ItemType Directory -Force -Path $buildRoot | Out-Null
    $buildRoot = [System.IO.Path]::GetFullPath($buildRoot)
    if ($buildRoot -match $asciiPattern) { throw "No ASCII build directory available; pass -OutDir with an ASCII path (e.g. C:\ThemePackBuild\s1-preview)" }
}
$objDir = Join-Path $buildRoot "obj"
$stageSrc = Join-Path $buildRoot "src"
New-Item -ItemType Directory -Force -Path $objDir | Out-Null
if (Test-Path -LiteralPath $stageSrc) { Remove-Item -LiteralPath $stageSrc -Recurse -Force }
Copy-Item -LiteralPath $src -Destination $stageSrc -Recurse -Force
Get-ChildItem -LiteralPath $objDir -Filter "*.obj" -File -ErrorAction SilentlyContinue | Remove-Item -Force

$sources = @(Get-ChildItem -LiteralPath $stageSrc -Recurse -File -Filter "*.cpp" | Sort-Object FullName)
if ($sources.Count -eq 0) { throw "No .cpp sources found under $stageSrc" }

$exeInBuild = Join-Path $buildRoot "ThemePack.InputPreview.exe"
$rsp = Join-Path $objDir "sources.rsp"
($sources | ForEach-Object { '"' + $_.FullName + '"' }) | Set-Content -LiteralPath $rsp -Encoding ASCII
$clArgs = '/nologo /std:c++17 /EHsc /MT /O2 /DUNICODE /D_UNICODE /utf-8 /W4 /I"' + $stageSrc + '" /Fe:"' + $exeInBuild + '" @"' + $rsp + '" /link /SUBSYSTEM:CONSOLE'
$cmd = 'call "' + $vcvars + '" >nul && cd /d "' + $objDir + '" && cl ' + $clArgs
& cmd.exe /d /s /c $cmd 2>&1 | Tee-Object -FilePath (Join-Path $OutDir "build.txt")
if ($LASTEXITCODE -ne 0) { Write-Error "S1 preview build failed (exit $LASTEXITCODE)"; exit 1 }
if (-not (Test-Path -LiteralPath $exeInBuild)) { Write-Error "S1 preview exe missing: $exeInBuild"; exit 1 }

$exe = Join-Path $OutDir "ThemePack.InputPreview.exe"
if ($exeInBuild -ne $exe) { Copy-Item -LiteralPath $exeInBuild -Destination $exe -Force }
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
Write-Output ("BUILD_OK exe=$exe sha256=$hash sources=" + $sources.Count + " buildRoot=" + $buildRoot)
