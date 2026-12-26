param(
    [string]$VMName = 'ThemePack-Win11-26H2',
    [string]$CheckpointName = 'clean',
    [string]$OutFile = ''
)
$ErrorActionPreference = 'Stop'
Import-Module Hyper-V
$log = New-Object System.Collections.Generic.List[string]
try {
    $cp = Get-VMCheckpoint -VMName $VMName -Name $CheckpointName -ErrorAction Stop
    $log.Add("restoring checkpoint: $CheckpointName ($($cp.Id))")
    Restore-VMCheckpoint -VMName $VMName -Name $CheckpointName -Confirm:$false
    $vm = Get-VM -Name $VMName
    if ([string]$vm.State -ne 'Running') {
        $log.Add("VM state after restore: $($vm.State); starting")
        Start-VM -Name $VMName
    }
    $deadline = (Get-Date).AddMinutes(5)
    $ready = $false
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 5
        $vm = Get-VM -Name $VMName
        $hb = ''
        try { $hb = [string](Get-VMIntegrationService -VMName $VMName | Where-Object Name -eq 'Heartbeat' | Select-Object -First 1).Status } catch { }
        $log.Add("poll state=$($vm.State) heartbeat=$hb ip=$((Get-VMNetworkAdapter -VMName $VMName | Select-Object -ExpandProperty IPAddresses) -join ',')")
        if ([string]$vm.State -eq 'Running' -and $hb -match 'OK') { $ready = $true; break }
        if ([string]$vm.State -eq 'Running' -and (Get-VMNetworkAdapter -VMName $VMName | Select-Object -ExpandProperty IPAddresses | Where-Object { $_ -like '172.*' })) { $ready = $true; break }
    }
    $log.Add("ready=$ready")
    $cps = @(Get-VMCheckpoint -VMName $VMName | ForEach-Object { $_.Name })
    $log.Add("checkpoints now: $($cps -join ', ')")
    $log.Add('RESTORE_DONE')
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
} catch {
    $log.Add("RESTORE_FAILED: $($_.Exception.Message)")
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
    exit 1
}
