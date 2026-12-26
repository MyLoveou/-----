param(
  [string]$VMName = 'ThemePack-Win11-26H2',
  [string]$Root = 'D:\VMs\ThemePackLab'
)
$ErrorActionPreference = 'Stop'
$log = Join-Path $PSScriptRoot 'create-vm.log'
try { Start-Transcript -Path $log -Force | Out-Null } catch {}

Write-Output "== create-vm $(Get-Date -Format o) admin=$((New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) =="
Import-Module Hyper-V -ErrorAction Stop

$existing = Get-VM -Name $VMName -ErrorAction SilentlyContinue
if ($existing) {
  Write-Output "VM already exists: $($existing.Name) state=$($existing.State)"
} else {
  $configDir = Join-Path $Root 'Config'
  $diskDir = Join-Path $Root 'Disks'
  $isoDir = Join-Path $Root 'ISO'
  foreach ($d in @($Root, $configDir, $diskDir, $isoDir)) { New-Item -ItemType Directory -Force -Path $d | Out-Null }
  $vhdx = Join-Path $diskDir "$VMName.vhdx"
  if (Test-Path $vhdx) { throw "VHDX already exists without VM: $vhdx" }

  Write-Output "Creating VM $VMName ..."
  New-VM -Name $VMName -Path $configDir -MemoryStartupBytes 8GB -Generation 2 `
         -SwitchName 'Default Switch' -NewVHDPath $vhdx -NewVHDSizeBytes 128GB | Out-Null

  Set-VMProcessor -VMName $VMName -Count 4 -ErrorAction Stop
  Set-VM -Name $VMName -AutomaticCheckpointsEnabled $false -CheckpointType Standard -ErrorAction Stop
  Set-VM -Name $VMName -Notes 'ThemePack Windows 11 clean test lab. Never run shell-modification tests on the host. Use checkpoints; clean baseline is the first checkpoint.' -ErrorAction Stop

  # Gen2 Windows 11 requirements: Secure Boot + vTPM.
  try {
    Enable-VMTPM -VMName $VMName -ErrorAction Stop
    Write-Output 'Enabled vTPM.'
  } catch {
    Write-Output "Enable-VMTPM failed: $($_.Exception.Message)"
  }
  try {
    Set-VMFirmware -VMName $VMName -EnableSecureBoot On -SecureBootTemplate 'MicrosoftWindows' -ErrorAction Stop
    Write-Output 'Secure Boot template set to MicrosoftWindows.'
  } catch {
    Write-Output "Set-VMFirmware failed: $($_.Exception.Message)"
  }

  # Add the later ISOs as SCSI DVD drives only when requested by the install script.
  Write-Output 'VM created.'
}

Write-Output '--- VM summary ---'
Get-VM -Name $VMName | Select-Object Name, State, Generation, ProcessorCount, MemoryStartup, AutomaticCheckpointsEnabled, Path, Notes | Format-List | Out-String | ForEach-Object { Write-Output $_ }
Get-VMSecurity -VMName $VMName | Select-Object Name, TpmEnabled, SecureBootEnabled | Format-List | Out-String | ForEach-Object { Write-Output $_ }
Get-VMFirmware -VMName $VMName | Select-Object SecureBoot, SecureBootTemplate | Format-List | Out-String | ForEach-Object { Write-Output $_ }
Get-VMNetworkAdapter -VMName $VMName | Select-Object Name, SwitchName, Status, MacAddress | Format-List | Out-String | ForEach-Object { Write-Output $_ }
Get-VMHardDiskDrive -VMName $VMName | Select-Object Name, Path | Format-List | Out-String | ForEach-Object { Write-Output $_ }

# Save a machine-readable summary (no secrets here).
$vm = Get-VM -Name $VMName
$sec = Get-VMSecurity -VMName $VMName
[pscustomobject]@{
  name = $vm.Name
  generation = [int]$vm.Generation
  processors = $vm.ProcessorCount
  memoryStartupBytes = $vm.MemoryStartup
  stateAtProbe = [string]$vm.State
  automaticCheckpointsEnabled = $vm.AutomaticCheckpointsEnabled
  checkpointType = [string]$vm.CheckpointType
  path = $vm.Path
  tpmEnabled = $sec.TpmEnabled
  secureBootEnabled = $sec.SecureBootEnabled
  switchName = (Get-VMNetworkAdapter -VMName $VMName | Select-Object -First 1).SwitchName
  vhdx = (Get-VMHardDiskDrive -VMName $VMName | Select-Object -First 1).Path
  recordedAt = (Get-Date -Format o)
} | ConvertTo-Json -Depth 4 | Set-Content -Encoding utf8 (Join-Path $PSScriptRoot 'vm-summary.json')

try { Stop-Transcript | Out-Null } catch {}
exit 0
