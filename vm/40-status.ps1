param([string]$VMName = 'ThemePack-Win11-26H2')
$ErrorActionPreference = 'Continue'
Import-Module Hyper-V -ErrorAction SilentlyContinue
$vm = Get-VM -Name $VMName -ErrorAction SilentlyContinue
if (-not $vm) { 'VM not found'; exit 1 }
$ip = @()
try { $ip = Get-VMNetworkAdapter -VMName $VMName | Select-Object -ExpandProperty IPAddresses } catch {}
$hb = ''
try { $hb = (Get-VMIntegrationService -VMName $VMName | Where-Object Name -eq 'Heartbeat' | Select-Object -First 1).Status } catch {}
$ics = @()
try { $ics = Get-VMIntegrationService -VMName $VMName | ForEach-Object { "$($_.Name)=$($_.Status)" } } catch {}
[pscustomobject]@{
  time = (Get-Date -Format o)
  state = [string]$vm.State
  status = [string]$vm.Status
  uptime = [string]$vm.Uptime
  cpuUsage = $vm.CPUUsage
  memoryAssignedMB = [math]::Round($vm.MemoryAssigned/1MB,0)
  ips = $ip
  heartbeat = $hb
  integrations = $ics
  checkpointCount = @((Get-VMCheckpoint -VMName $VMName -ErrorAction SilentlyContinue)).Count
  at = (Get-Date -Format o)
} | ConvertTo-Json -Depth 4 | Tee-Object -FilePath (Join-Path $PSScriptRoot 'vm-status.json')
