# Build the classic Win32 EDIT host for S1 host-matrix evidence (MSVC 2022 BuildTools, /MT, x64).
# The repo path contains non-ASCII characters, so compile in an ASCII temp directory and copy the exe back.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Resolve-Path (Join-Path $here '..\..\..\..') | Select-Object -ExpandProperty Path
$out = Join-Path $repoRoot 'artifacts\s1-hosts'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$build = Join-Path $env:TEMP 'themepack-win32-host-build'
New-Item -ItemType Directory -Force -Path $build | Out-Null
Copy-Item -LiteralPath (Join-Path $here 'win32_edit_host.cpp') -Destination (Join-Path $build 'win32_edit_host.cpp') -Force
$vcvars = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat'
$cmd = 'call "' + $vcvars + '" >nul && cd /d "' + $build + '" && cl /nologo /std:c++17 /EHsc /MT /O2 /utf-8 /DUNICODE /D_UNICODE win32_edit_host.cpp /Fe:ThemePack.S1.Win32Host.exe /link /SUBSYSTEM:WINDOWS user32.lib gdi32.lib'
$log = Join-Path $out 'build-win32-host.log'
& cmd.exe /c $cmd *> $log
if ($LASTEXITCODE -ne 0) { throw "Win32 host build failed; see $log" }
$exe = Join-Path $build 'ThemePack.S1.Win32Host.exe'
Copy-Item -LiteralPath $exe -Destination (Join-Path $out 'ThemePack.S1.Win32Host.exe') -Force
"BUILD_OK exe=$exe size=$((Get-Item -LiteralPath $exe).Length) sha256=$((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash)"
