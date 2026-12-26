$ErrorActionPreference = 'Stop'
$themepack = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$env:DOTNET_ROOT = Join-Path $themepack '.tools\dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$dotnet = Join-Path $themepack '.tools\dotnet\dotnet.exe'
$exe = Join-Path $themepack 'themec\bin\Release\net10.0\themec.exe'
$ev = Join-Path $PSScriptRoot 'evidence\m1-01'
$samples = Join-Path $themepack 'samples\aurora-mini'
$golden = Join-Path $themepack 'contracts\fixtures\golden-pack-aurora-mini'
$summary = New-Object System.Collections.Generic.List[string]
$script:pass = 0; $script:fail = 0
function L([string]$s) { $script:summary.Add($s); Write-Output $s }
function Check([string]$name, [bool]$cond, [string]$detail = '') {
    if ($cond) { $script:pass++; L "PASS $name $detail" } else { $script:fail++; L "FAIL $name $detail" }
}
function Invoke-Tool([string[]]$a, [string]$logName) {
    $out = & $exe @a 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    if ($logName) { [System.IO.File]::WriteAllText((Join-Path $ev $logName), (($out -join "`n") + "`n"), [System.Text.UTF8Encoding]::new($false)) }
    return [pscustomobject]@{ Code = $code; Out = ($out -join "`n") }
}
function FileHashes([string]$dir) {
    $map = @{}
    Get-ChildItem $dir -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring((Resolve-Path $dir).Path.Length + 1).Replace('\', '/')
        $map[$rel] = (Get-FileHash $_.FullName -Algorithm SHA256).Hash
    }
    return $map
}
try {
    Get-ChildItem $ev -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $ev | Out-Null
    L "M1 themec v0 evidence - $(Get-Date -Format o)"
    L "host=$env:COMPUTERNAME (host sandbox; no VM/native-system writes; artifacts/evidence only)"
    & $dotnet build (Join-Path $themepack 'themec\ThemePack.Themec.csproj') -c Release --nologo 2>&1 | Out-File -LiteralPath (Join-Path $ev 'build.log') -Encoding utf8
    Check 'themec build' (($LASTEXITCODE -eq 0) -and (Test-Path $exe))
    $v = Invoke-Tool @('version') 'version.txt'; L "themec version: $($v.Out)"; Check 'version' ($v.Code -eq 0)

    # init -> validate -> compile -> verify; compare with committed sample & golden pack
    $src = Join-Path $ev 'source'
    $r = Invoke-Tool @('init', $src, '--force') 'init.txt'; Check 'init exit 0' ($r.Code -eq 0)
    $srcH = FileHashes $src; $sampleH = FileHashes $samples; $sampleH.Remove('README.md')
    $sameSource = ($srcH.Count -eq $sampleH.Count) -and ($srcH.Keys | Where-Object { $srcH[$_] -ne $sampleH[$_] } | Measure-Object).Count -eq 0
    Check 'init output equals samples/aurora-mini (bytes)' $sameSource "files=$($srcH.Count)"
    $r = Invoke-Tool @('validate', $src, '--json') 'validate.json'; Check 'validate exit 0 + ok' ($r.Code -eq 0 -and $r.Out -match '"ok":true')
    $r = Invoke-Tool @('validate', $samples) 'validate-sample.txt'; Check 'sample validate exit 0' ($r.Code -eq 0)

    $pack = Join-Path $ev 'pack'
    $ir = Join-Path $ev 'ir.json'
    $r = Invoke-Tool @('compile', $src, '--out', $pack, '--emit-ir', $ir) 'compile.txt'; Check 'compile exit 0' ($r.Code -eq 0) $r.Out.Split("`n")[-1]
    Check 'IR emitted' (Test-Path $ir)
    $genA = ((Get-Content (Join-Path $pack 'manifest.json') -Raw | ConvertFrom-Json).generation)
    L "generation=$genA"
    $r = Invoke-Tool @('compile', $src, '--out', (Join-Path $ev 'pack-b')) 'compile-b.txt'; Check 'compile-b exit 0' ($r.Code -eq 0)
    $packH = FileHashes $pack; $packBH = FileHashes (Join-Path $ev 'pack-b')
    $diffAB = @($packH.Keys | Where-Object { $packH[$_] -ne $packBH[$_] })
    Check 'compile twice -> byte-identical pack' ($diffAB.Count -eq 0 -and $packH.Count -eq $packBH.Count) "files=$($packH.Count)"
    $goldH = FileHashes $golden
    $diffGolden = @($packH.Keys | Where-Object { $packH[$_] -ne $goldH[$_] })
    Check 'compiled pack equals golden-pack fixture' ($diffGolden.Count -eq 0 -and $packH.Count -eq $goldH.Count) "files=$($packH.Count)"
    $r = Invoke-Tool @('verify', $pack) 'verify-pack.txt'; Check 'verify pack dir exit 0' ($r.Code -eq 0)
    $r = Invoke-Tool @('verify', $pack, '--json') 'verify-pack.json'; Check 'verify pack json ok+generation' ($r.Code -eq 0 -and $r.Out -match [regex]::Escape($genA))

    $zip = Join-Path $ev 'aurora-mini.themepack'; $zipB = Join-Path $ev 'aurora-mini-b.themepack'
    $r = Invoke-Tool @('export', $samples, '--out', $zip) 'export.txt'; Check 'export exit 0' ($r.Code -eq 0)
    $r = Invoke-Tool @('export', $samples, '--out', $zipB) 'export-b.txt'; Check 'export-b exit 0' ($r.Code -eq 0)
    $hashA = (Get-FileHash $zip -Algorithm SHA256).Hash; $hashB = (Get-FileHash $zipB -Algorithm SHA256).Hash
    Check 'export twice -> identical zip sha256' ($hashA -eq $hashB) "zipSha256=$hashA"
    $r = Invoke-Tool @('verify', $zip) 'verify-zip.txt'; Check 'verify .themepack zip exit 0' ($r.Code -eq 0)

    # negative source cases
    $badRef = Join-Path $ev 'bad-token-ref'; Copy-Item $src $badRef -Recurse
    $bp = Join-Path $badRef 'tokens\base.json'; (Get-Content $bp -Raw).Replace('"$ref": "color.surface.fg"', '"$ref": "color.missing.fg"') | Set-Content $bp -Encoding UTF8 -NoNewline
    $r = Invoke-Tool @('validate', $badRef, '--json') 'negative-token-ref.json'
    Check 'negative token ref -> E_CMP_TOKEN_UNRESOLVED exit 1' ($r.Code -eq 1 -and $r.Out -match 'E_CMP_TOKEN_UNRESOLVED')

    $cycle = Join-Path $ev 'bad-token-cycle'; Copy-Item $src $cycle -Recurse
    $cp = Join-Path $cycle 'tokens\base.json'; $ct = Get-Content $cp -Raw
    $ct = $ct.Replace('"radius.card": {"$type": "number", "$value": 12}', '"radius.card": {"$ref": "space.gap"}')
    $ct = $ct.Replace('"space.gap": {"$type": "number", "$value": 8}', '"space.gap": {"$ref": "radius.card"}')
    $ct | Set-Content $cp -Encoding UTF8 -NoNewline
    $r = Invoke-Tool @('validate', $cycle, '--json') 'negative-token-cycle.json'
    Check 'negative token cycle -> E_CMP_TOKEN_CYCLE exit 1' ($r.Code -eq 1 -and $r.Out -match 'E_CMP_TOKEN_CYCLE')

    $unk = Join-Path $ev 'bad-capability-unknown'; Copy-Item $src $unk -Recurse
    $up = Join-Path $unk 'surfaces\wallpaper\spec.json'; (Get-Content $up -Raw).Replace('"capability": "wallpaper.image"', '"capability": "wallpaper.nope"') | Set-Content $up -Encoding UTF8 -NoNewline
    $r = Invoke-Tool @('validate', $unk, '--json') 'negative-capability-unknown.json'
    Check 'negative unknown capability -> E_CMP_CAPABILITY_UNKNOWN exit 1' ($r.Code -eq 1 -and $r.Out -match 'E_CMP_CAPABILITY_UNKNOWN')

    $unav = Join-Path $ev 'bad-capability-unavailable'; Copy-Item $src $unav -Recurse
    $ap = Join-Path $unav 'surfaces\wallpaper\spec.json'; (Get-Content $ap -Raw).Replace('"capability": "wallpaper.image"', '"capability": "wallpaper.gif"') | Set-Content $ap -Encoding UTF8 -NoNewline
    $r = Invoke-Tool @('validate', $unav, '--json') 'negative-capability-unavailable.json'
    Check 'negative unavailable capability -> E_CMP_CAPABILITY_UNAVAILABLE exit 1' ($r.Code -eq 1 -and $r.Out -match 'E_CMP_CAPABILITY_UNAVAILABLE')

    # tamper pack: artifact byte append
    $tamper = Join-Path $ev 'tampered-pack'; Copy-Item $pack $tamper -Recurse
    $tp = Join-Path $tamper 'artifacts\wallpaper\native\static.dark.json'
    [System.IO.File]::AppendAllText($tp, ' ', [System.Text.UTF8Encoding]::new($false))
    $r = Invoke-Tool @('verify', $tamper, '--json') 'negative-tampered-pack.json'
    Check 'tampered artifact -> E_PACK_INTEGRITY_FAILED exit 1' ($r.Code -eq 1 -and $r.Out -match 'E_PACK_INTEGRITY_FAILED')

    # tamper pack: extra exe
    $extra = Join-Path $ev 'extra-exe-pack'; Copy-Item $pack $extra -Recurse
    [System.IO.File]::WriteAllBytes((Join-Path $extra 'evil.exe'), [byte[]](0x4D,0x5A,0x90,0x00))
    $r = Invoke-Tool @('verify', $extra, '--json') 'negative-extra-exe.json'
    Check 'extra exe in pack -> E_PACK_FORBIDDEN_FILE exit 1' ($r.Code -eq 1 -and $r.Out -match 'E_PACK_FORBIDDEN_FILE')

    # tamper pack: manifest generation mismatch
    $gen = Join-Path $ev 'bad-generation-pack'; Copy-Item $pack $gen -Recurse
    $mp = Join-Path $gen 'manifest.json'; $mt = Get-Content $mp -Raw
    $badGen = ($genA -replace 'a$', 'b')
    [System.IO.File]::WriteAllText($mp, $mt.Replace($genA, $badGen), [System.Text.UTF8Encoding]::new($false))
    $newMHash = (Get-FileHash $mp -Algorithm SHA256).Hash.ToLower(); $newMSize = (Get-Item $mp).Length
    $ip = Join-Path $gen 'integrity.json'; $ij = Get-Content $ip -Raw | ConvertFrom-Json
    foreach ($f in $ij.files) { if ($f.path -eq 'manifest.json') { $f.sha256 = $newMHash; $f.size = $newMSize } }
    [System.IO.File]::WriteAllText($ip, ($ij | ConvertTo-Json -Depth 10), [System.Text.UTF8Encoding]::new($false))
    $r = Invoke-Tool @('verify', $gen, '--json') 'negative-generation-mismatch.json'
    Check 'manifest generation mismatch -> E_PACK_GENERATION_MISMATCH exit 1' ($r.Code -eq 1 -and $r.Out -match 'E_PACK_GENERATION_MISMATCH')

    # JSON Schema contracts
    $py = & python (Join-Path $themepack 'scripts\validate-contracts.py') 2>&1 | ForEach-Object { "$_" }
    $pyCode = $LASTEXITCODE
    [System.IO.File]::WriteAllText((Join-Path $ev 'contracts-validation.txt'), (($py -join "`n") + "`n"), [System.Text.UTF8Encoding]::new($false))
    Check 'JSON Schema contract validation' ($pyCode -eq 0 -and ($py -join "`n") -match 'CONTRACTS_OK')

    L "SUMMARY pass=$($script:pass) fail=$($script:fail) generation=$genA zipSha256=$hashA"
    [System.IO.File]::WriteAllText((Join-Path $ev 'summary.txt'), (($script:summary -join "`n") + "`n"), [System.Text.UTF8Encoding]::new($false))
    if ($script:fail -gt 0) { exit 1 }
    exit 0
} catch {
    L "ERROR: $($_.Exception.Message)"
    L $_.ScriptStackTrace
    [System.IO.File]::WriteAllText((Join-Path $ev 'summary.txt'), (($script:summary -join "`n") + "`n"), [System.Text.UTF8Encoding]::new($false))
    exit 1
}
