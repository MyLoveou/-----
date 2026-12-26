param(
    [string]$VMName = 'ThemePack-Win11-26H2',
    [string]$OutFile = ''
)
$ErrorActionPreference = 'Stop'
Import-Module Hyper-V
$vm = Get-VM -Name $VMName
$cps = @(Get-VMCheckpoint -VMName $VMName | Sort-Object CreationTime | ForEach-Object {
    [pscustomobject]@{ Name = $_.Name; Id = $_.Id.ToString(); CreationTime = $_.CreationTime.ToString('o'); ParentCheckpointName = $_.ParentCheckpointName; State = [string]$_.State }
})
$obj = [pscustomobject]@{
    time = (Get-Date -Format o)
    vm = $VMName
    state = [string]$vm.State
    status = [string]$vm.Status
    uptime = [string]$vm.Uptime
    memoryAssignedMB = [math]::Round($vm.MemoryAssigned/1MB,0)
    checkpoints = $cps
}
$json = $obj | ConvertTo-Json -Depth 5
if ($OutFile) { $json | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
$json
