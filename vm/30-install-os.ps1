param(
  [string]$VMName = 'ThemePack-Win11-26H2',
  [string]$Root = 'D:\VMs\ThemePackLab',
  [string]$Iso = 'D:\VMs\ThemePackLab\ISO\Windows11_Client_x64_zh-cn_26300_9457.iso',
  [string]$AnswerIso = 'D:\VMs\ThemePackLab\ISO\ThemePackLab-answer.iso'
)
$ErrorActionPreference = 'Stop'
$log = Join-Path $PSScriptRoot 'install-os.log'
Start-Transcript -Path $log -Force | Out-Null
try {
  Import-Module Hyper-V -ErrorAction Stop
  $vm = Get-VM -Name $VMName -ErrorAction Stop
  if ($vm.State -ne 'Off') { throw "VM must be Off before attaching install media (state=$($vm.State))" }
  foreach ($p in @($Iso, $AnswerIso)) { if (-not (Test-Path $p)) { throw "missing: $p" } }

  $sec = Get-VMSecurity -VMName $VMName
  $fw = Get-VMFirmware -VMName $VMName
  Write-Output "vTPM=$($sec.TpmEnabled) SecureBoot=$($fw.SecureBoot) Template=$($fw.SecureBootTemplate)"
  if (-not $sec.TpmEnabled) { throw 'vTPM is not enabled' }
  if ($fw.SecureBoot -ne 'On') { throw 'Secure Boot is not On' }

  # Attach the two ISOs at fixed SCSI locations (idempotent).
  $have = Get-VMDvdDrive -VMName $VMName -ErrorAction SilentlyContinue
  if (-not ($have | Where-Object { $_.Path -eq $Iso })) {
    Add-VMDvdDrive -VMName $VMName -Path $Iso -ControllerNumber 0 -ControllerLocation 1 -ErrorAction Stop
    Write-Output "attached OS ISO -> SCSI 0:1"
  }
  if (-not ($have | Where-Object { $_.Path -eq $AnswerIso })) {
    Add-VMDvdDrive -VMName $VMName -Path $AnswerIso -ControllerNumber 0 -ControllerLocation 2 -ErrorAction Stop
    Write-Output "attached answer ISO -> SCSI 0:2"
  }

  $hdd = Get-VMHardDiskDrive -VMName $VMName | Select-Object -First 1
  $osDvd = Get-VMDvdDrive -VMName $VMName | Where-Object { $_.Path -eq $Iso } | Select-Object -First 1
  if (-not $hdd -or -not $osDvd) { throw 'could not resolve boot devices' }
  # HDD first: empty disk is skipped on the very first boot, so the ISO runs once.
  # After Windows writes its boot files, later reboots go straight to the HDD.
  Set-VMFirmware -VMName $VMName -BootOrder @($hdd, $osDvd) -ErrorAction Stop

  Write-Output '--- devices ---'
  Get-VMDvdDrive -VMName $VMName | Select-Object Path,ControllerNumber,ControllerLocation | Format-Table -AutoSize | Out-String | Write-Output
  $fw2 = Get-VMFirmware -VMName $VMName
  Write-Output '--- boot order ---'
  $fw2.BootOrder | Select-Object BootType,Device | Format-List | Out-String | Write-Output

  $bootAt = Get-Date
  Start-VM -Name $VMName -ErrorAction Stop
  Set-Content -Encoding utf8 (Join-Path $PSScriptRoot 'install-start.json') ([pscustomobject]@{ vm = $VMName; startedAt = $bootAt.ToString('o'); iso = $Iso; answerIso = $AnswerIso } | ConvertTo-Json)
  Write-Output "STARTED VM at $($bootAt.ToString('o'))"
} catch {
  Write-Output ('ERROR: ' + ($_ | Out-String))
  exit 1
} finally {
  Stop-Transcript | Out-Null
}
exit 0
