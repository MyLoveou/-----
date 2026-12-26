$ErrorActionPreference = 'Continue'
$env:GIT_TERMINAL_PROMPT = '0'
$root = $PSScriptRoot
$up = Join-Path $root 'upstream'
$log = Join-Path $root 'clone-upstream.log'
function Log([string]$s) { Write-Output $s; Add-Content -Path $log -Encoding utf8 -Value $s }
Set-Content -Path $log -Encoding utf8 -Value "clone-upstream $(Get-Date -Format o)"

function Clone-One([string]$name, [string]$url, [string]$branch = '') {
  $dir = Join-Path $up $name
  if (Test-Path (Join-Path $dir '.git')) { Log "SKIP exists: $name"; return }
  Log "=== cloning $name @ $branch $(Get-Date -Format o) ==="
  $t = Get-Date
  if ($branch) {
    & git clone --depth 1 --single-branch --branch $branch $url $dir 2>&1 | ForEach-Object { Log $_ }
  } else {
    & git clone --depth 1 --single-branch $url $dir 2>&1 | ForEach-Object { Log $_ }
  }
  Log ("exit=$LASTEXITCODE seconds=" + [math]::Round(((Get-Date)-$t).TotalSeconds,1))
  if (Test-Path (Join-Path $dir '.git')) {
    $commit = (& git -C $dir rev-parse HEAD 2>$null).Trim()
    $date = (& git -C $dir log -1 --format='%cI' 2>$null).Trim()
    Log "  HEAD=$commit  date=$date"
  }
}

Clone-One 'lively' 'https://github.com/rocksdanister/lively.git' 'core-separation'
Clone-One 'rainmeter' 'https://github.com/rainmeter/rainmeter.git'
Clone-One 'BongoCat' 'https://github.com/ayangweb/BongoCat.git'
Clone-One 'weasel' 'https://github.com/rime/weasel.git'
Clone-One 'librime' 'https://github.com/rime/librime.git'
Clone-One 'Open-Shell-Menu' 'https://github.com/Open-Shell/Open-Shell-Menu.git'

# VPet is 1.6GB; partial + sparse checkout of the code we need.
$vp = Join-Path $up 'VPet'
if (-not (Test-Path (Join-Path $vp '.git'))) {
  Log "=== cloning VPet (partial, sparse) $(Get-Date -Format o) ==="
  $t = Get-Date
  & git clone --depth 1 --filter=blob:none --sparse --single-branch --branch main 'https://github.com/LorisYounger/VPet.git' $vp 2>&1 | ForEach-Object { Log $_ }
  Log ("exit=$LASTEXITCODE seconds=" + [math]::Round(((Get-Date)-$t).TotalSeconds,1))
  if (Test-Path (Join-Path $vp '.git')) {
    & git -C $vp sparse-checkout set --cone 'VPet-Simulator.Core' 'VPet-Simulator.Tool' 'VPet-Simulator.Windows.Interface' 2>&1 | ForEach-Object { Log $_ }
    Log ("sparse exit=$LASTEXITCODE")
  }
} else { Log 'SKIP exists: VPet' }

foreach ($n in 'lively','rainmeter','BongoCat','weasel','librime','Open-Shell-Menu','VPet') {
  $d = Join-Path $up $n
  if (Test-Path (Join-Path $d '.git')) {
    $sz = (Get-ChildItem -LiteralPath $d -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum
    Log ("DONE $n files=" + @(Get-ChildItem -LiteralPath $d -Recurse -File -ErrorAction SilentlyContinue).Count + " bytes=" + $sz)
  } else { Log "MISSING $n" }
}
Log "=== all done $(Get-Date -Format o) ==="
