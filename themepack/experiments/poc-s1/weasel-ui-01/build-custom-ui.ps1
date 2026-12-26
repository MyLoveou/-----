# Rebuild S1 in-host custom candidate UI on top of the pinned Weasel checkout.
# Inputs: repo ThemePack.InputPreview + files/ThemePackPanel.* + weasel-ui.patch (tracked WeaselUI files only).
# This does NOT install/register anything on the host; it only builds in the local build cache.
param(
    [string]$WeaselRoot = 'C:\ThemePackBuild\weasel',
    [string]$OutDir = '',
    [string]$LogPath = ''
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Resolve-Path (Join-Path $here '..\..\..') | Select-Object -ExpandProperty Path
if (-not $OutDir) { $OutDir = Join-Path $repoRoot 'artifacts\s1-weasel-ui' }
if (-not $LogPath) { $LogPath = Join-Path $OutDir 'build.log' }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
if (-not (Test-Path -LiteralPath (Join-Path $WeaselRoot 'WeaselUI\WeaselUI.vcxproj'))) {
    throw "Weasel checkout not found: $WeaselRoot"
}

# 1) Sync the ThemePack.InputPreview renderer/model sources into the ASCII Weasel build tree.
$previewSrc = Join-Path $repoRoot 'src\ThemePack.InputPreview'
$previewDst = Join-Path $WeaselRoot 'WeaselUI\themepack\InputPreview'
if (Test-Path -LiteralPath $previewDst) { Remove-Item -LiteralPath $previewDst -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $previewDst) | Out-Null
Copy-Item -LiteralPath $previewSrc -Destination $previewDst -Recurse -Force

# 2) Install the S1 adapter files.
$filesDir = Join-Path $here 'files'
foreach ($name in @('ThemePackPanel.h', 'ThemePackPanel.cpp')) {
    Copy-Item -LiteralPath (Join-Path $filesDir $name) -Destination (Join-Path $WeaselRoot ('WeaselUI\' + $name)) -Force
}

# 3) Apply the WeaselUI cpp/vcxproj patch only if it is not already applied.
$patch = Join-Path $here 'weasel-ui.patch'
& git -C $WeaselRoot apply --check --reverse $patch 2>$null
if ($LASTEXITCODE -ne 0) {
    & git -C $WeaselRoot apply --check $patch
    if ($LASTEXITCODE -ne 0) { throw 'weasel-ui.patch does not apply to this Weasel checkout' }
    & git -C $WeaselRoot apply $patch
    if ($LASTEXITCODE -ne 0) { throw 'git apply failed' }
}

# 4) Build the TSF (which links WeaselUI.lib including ThemePackPanel + InputPreview).
$msbuild = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe'
if (-not (Test-Path -LiteralPath $msbuild)) { throw "MSBuild not found: $msbuild" }
$args = @(
    (Join-Path $WeaselRoot 'WeaselTSF\WeaselTSF.vcxproj'), '/t:Build', '/p:Configuration=Release', '/p:Platform=x64',
    ('/p:SolutionDir=' + $WeaselRoot + '\'), '/p:BOOST_ROOT=C:\ThemePackBuild\boost_1_88_0', '/p:PLATFORM_TOOLSET=v143',
    '/m', '/nr:false', '/v:minimal'
)
& $msbuild @args *> $LogPath
if ($LASTEXITCODE -ne 0) { throw "msbuild failed; see $LogPath" }
$dll = Join-Path $WeaselRoot 'output\weaselx64.dll'
$hash = (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
Copy-Item -LiteralPath $dll -Destination (Join-Path $OutDir 'weaselx64.dll') -Force
"BUILD_OK dll=$dll size=$((Get-Item -LiteralPath $dll).Length) sha256=$hash log=$LogPath"
