param(
  [string]$Iso = 'D:\VMs\ThemePackLab\ISO\Windows11_Client_x64_zh-cn_26300_9457.iso'
)
$ErrorActionPreference = 'Stop'
$log = Join-Path $PSScriptRoot 'inspect-iso.log'
Start-Transcript -Path $log -Force | Out-Null
try {
  if (-not (Test-Path $Iso)) { throw "ISO not found: $Iso" }
  $fi = Get-Item $Iso
  Write-Output ("ISO: {0}  bytes={1}  sha256={2}" -f $fi.FullName, $fi.Length, (Get-FileHash -Algorithm SHA256 -Path $Iso).Hash)

  $already = Get-DiskImage -ImagePath $Iso -ErrorAction SilentlyContinue
  if (-not ($already -and $already.Attached)) {
    Write-Output 'Mounting ISO read-only...'
    Mount-DiskImage -ImagePath $Iso -Access ReadOnly | Out-Null
  }
  Start-Sleep -Seconds 2
  $di = Get-DiskImage -ImagePath $Iso
  Write-Output ("Attached={0}" -f $di.Attached)
  $vol = $di | Get-Volume
  $vol | Format-List DriveLetter,FileSystemLabel,Size,SizeRemaining | Out-String | Write-Output
  $drive = $vol.DriveLetter
  if (-not $drive) { throw 'ISO got no drive letter' }
  $root = "${drive}:\"
  Get-ChildItem -LiteralPath $root -Force | Select-Object Name,Mode,Length | Format-Table -AutoSize | Out-String | Write-Output
  $wim = Join-Path $root 'sources\install.wim'
  $esd = Join-Path $root 'sources\install.esd'
  $img = if (Test-Path $wim) { $wim } elseif (Test-Path $esd) { $esd } else { $null }
  if (-not $img) { throw 'No install.wim/install.esd found' }
  Write-Output "Image file: $img"
  $dism = Join-Path $env:SystemRoot 'System32\Dism.exe'
  & $dism /English /Get-WimInfo /WimFile:$img | Tee-Object -FilePath (Join-Path $PSScriptRoot 'wiminfo.txt') | Write-Output
  Write-Output '--- volume readme?'
  if (Test-Path (Join-Path $root 'readme.txt')) { Get-Content -LiteralPath (Join-Path $root 'readme.txt') -TotalCount 20 }
  [pscustomobject]@{ iso = $Iso; drive = "$drive"; image = $img; attached = $di.Attached; probedAt = (Get-Date -Format o) } | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $PSScriptRoot 'iso-summary.json')
} catch {
  Write-Output ('ERROR: ' + ($_ | Out-String))
} finally {
  Stop-Transcript | Out-Null
}
