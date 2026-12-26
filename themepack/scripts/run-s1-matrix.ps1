param(
    [Parameter(Mandatory)][string]$ExePath,
    [Parameter(Mandatory)][string]$InputsDir,
    [Parameter(Mandatory)][string]$OutDir,
    [ValidateSet("host", "vm")][string]$RunContext = "host"
)
$ErrorActionPreference = "Continue"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$ExePath = [System.IO.Path]::GetFullPath($ExePath)
$InputsDir = [System.IO.Path]::GetFullPath($InputsDir)
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
if (-not (Test-Path -LiteralPath $ExePath)) { Write-Error "exe missing: $ExePath"; exit 2 }
$themes = @(Get-ChildItem -LiteralPath $InputsDir -Filter "theme-*.json" | Sort-Object Name)
$contexts = @(Get-ChildItem -LiteralPath $InputsDir -Filter "context-*.json" | Sort-Object Name)
if ($themes.Count -eq 0 -or $contexts.Count -eq 0) { Write-Error "no theme/context inputs in $InputsDir"; exit 2 }
$dpis = @(96, 144, 192)
$renders = @()
$failed = @()
foreach ($theme in $themes) {
    foreach ($ctx in $contexts) {
        foreach ($dpi in $dpis) {
            $stem = [System.IO.Path]::GetFileNameWithoutExtension($theme.Name) + "__" + [System.IO.Path]::GetFileNameWithoutExtension($ctx.Name) + "__dpi" + $dpi
            $png = Join-Path $OutDir ($stem + ".png")
            $rep = Join-Path $OutDir ($stem + ".report.json")
            & $ExePath --theme $theme.FullName --context $ctx.FullName --out $png --dpi $dpi --report $rep | Out-Null
            $code = $LASTEXITCODE
            if ($code -ne 0 -or -not (Test-Path -LiteralPath $png) -or -not (Test-Path -LiteralPath $rep)) {
                $failed += [pscustomobject]@{ theme = $theme.Name; context = $ctx.Name; dpi = $dpi; exitCode = $code; png = $png }
                continue
            }
            $r = Get-Content -LiteralPath $rep -Raw -Encoding UTF8 | ConvertFrom-Json
            $renders += [pscustomobject]@{
                theme = [System.IO.Path]::GetFileNameWithoutExtension($theme.Name)
                context = [System.IO.Path]::GetFileNameWithoutExtension($ctx.Name)
                dpi = $dpi
                themeId = $r.themeId
                themeName = $r.themeName
                preset = $r.preset
                layout = $r.layout
                windowDip = $r.windowDip
                bitmapPx = $r.bitmapPx
                candidateCount = $r.candidateCount
                highlighted = $r.highlighted
                fonts = $r.fonts
                elapsedMs = $r.elapsedMs
                png = [System.IO.Path]::GetFileName($png)
                pngBytes = (Get-Item -LiteralPath $png).Length
                report = [System.IO.Path]::GetFileName($rep)
            }
        }
    }
}
$checks = New-Object System.Collections.Generic.List[object]
function Add-Check([string]$name, [bool]$ok, $detail = $null) {
    $checks.Add([pscustomobject]@{ name = $name; ok = $ok; detail = $detail })
}
Add-Check "exe exists and hash recorded" (Test-Path -LiteralPath $ExePath)
Add-Check "all renders produced" ($renders.Count -eq ($themes.Count * $contexts.Count * $dpis.Count)) "renders=$($renders.Count) failed=$($failed.Count)"
Add-Check "all PNGs non-trivial" (@($renders | Where-Object { $_.pngBytes -lt 2000 }).Count -eq 0)
foreach ($theme in $themes) {
    foreach ($ctx in $contexts) {
        $base = @($renders | Where-Object { $_.theme -eq [System.IO.Path]::GetFileNameWithoutExtension($theme.Name) -and $_.context -eq [System.IO.Path]::GetFileNameWithoutExtension($ctx.Name) })
        $r96 = $base | Where-Object dpi -eq 96
        $r144 = $base | Where-Object dpi -eq 144
        $r192 = $base | Where-Object dpi -eq 192
        if ($r96 -and $r144 -and $r192) {
            $ok144 = ([math]::Abs([int]$r144[0].bitmapPx.width - [math]::Round([double]$r96[0].bitmapPx.width * 1.5)) -le 2) -and ([math]::Abs([int]$r144[0].bitmapPx.height - [math]::Round([double]$r96[0].bitmapPx.height * 1.5)) -le 2)
            $ok192 = ([math]::Abs([int]$r192[0].bitmapPx.width - [math]::Round([double]$r96[0].bitmapPx.width * 2.0)) -le 2) -and ([math]::Abs([int]$r192[0].bitmapPx.height - [math]::Round([double]$r96[0].bitmapPx.height * 2.0)) -le 2)
            Add-Check ("DPI 150% geometry " + $r96[0].theme + " / " + $r96[0].context) $ok144
            Add-Check ("DPI 200% geometry " + $r96[0].theme + " / " + $r96[0].context) $ok192
        } else {
            Add-Check ("DPI matrix present " + $theme.Name + " / " + $ctx.Name) $false
        }
    }
}
Add-Check "distinct highlighted-index render (english highlight 1)" (@($renders | Where-Object { $_.context -eq 'context-english' -and $_.highlighted -eq 1 }).Count -eq 6)
$bad = 0
foreach ($c in $checks) { if (-not $c.ok) { $bad++ } }
$summary = [pscustomobject]@{
    schema = "themepack-s1-preview-evidence/v0.1"
    at = (Get-Date -Format o)
    runContext = $RunContext
    machine = $env:COMPUTERNAME
    os = [System.Environment]::OSVersion.VersionString
    exe = $ExePath
    exeSha256 = (Get-FileHash -LiteralPath $ExePath -Algorithm SHA256).Hash
    inputsDir = $InputsDir
    outDir = $OutDir
    themes = @($themes | ForEach-Object { $_.Name })
    contexts = @($contexts | ForEach-Object { $_.Name })
    dpis = $dpis
    renders = $renders
    failed = $failed
    checks = $checks
    status = if ($failed.Count -eq 0 -and $bad -eq 0) { "PASS" } else { "FAIL" }
    notG1 = $true
    note = "S1 read-only candidate renderer spike only. Not WeaselTSF/Server/librime integration; no in-host candidate window, click or commit; no G1/D17 conclusion. Headless WIC PNGs rendered without touching user config/TSF."
}
$summaryPath = Join-Path $OutDir "summary.json"
$summary | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $summaryPath -Encoding UTF8
Write-Output ("S1 preview: status=$($summary.status) renders=$($renders.Count) checks=$($checks.Count - $bad)/$($checks.Count) out=$OutDir")
if ($summary.status -ne "PASS") {
    foreach ($f in $failed) { Write-Output ("FAILED " + ($f | ConvertTo-Json -Compress)) }
    exit 1
}
exit 0
