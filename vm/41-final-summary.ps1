$ErrorActionPreference = 'Stop'
Import-Module Hyper-V
$name = 'ThemePack-Win11-26H2'
$vm = Get-VM -Name $name
$sec = Get-VMSecurity -VMName $name
$fw = Get-VMFirmware -VMName $name
$mem = Get-VMMemory -VMName $name
$adapter = Get-VMNetworkAdapter -VMName $name | Select-Object -First 1
$dvd = @(Get-VMDvdDrive -VMName $name -ErrorAction SilentlyContinue | ForEach-Object { $_.Path })
$checkpoints = @(Get-VMCheckpoint -VMName $name | ForEach-Object { [pscustomobject]@{ name = $_.Name; type = [string]$_.SnapshotType; created = $_.CreationTime.ToString('o') } })
$hdd = Get-VMHardDiskDrive -VMName $name | Select-Object -First 1
$result = [pscustomobject]@{
  recordedAt = (Get-Date -Format o)
  vmName = $vm.Name
  state = [string]$vm.State
  generation = [int]$vm.Generation
  processors = $vm.ProcessorCount
  memoryGB = [math]::Round($mem.Startup/1GB,1)
  dynamicMemory = $mem.DynamicMemoryEnabled
  secureBoot = [string]$fw.SecureBoot
  secureBootTemplate = [string]$fw.SecureBootTemplate
  tpmEnabled = $sec.TpmEnabled
  switch = $adapter.SwitchName
  ipAddresses = @($adapter.IPAddresses)
  dvds = $dvd
  vhdx = $hdd.Path
  automaticCheckpoints = $vm.AutomaticCheckpointsEnabled
  checkpoints = $checkpoints
  notes = $vm.Notes
}
$result | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 (Join-Path $PSScriptRoot 'vm-summary.json')
$result | ConvertTo-Json -Depth 6
