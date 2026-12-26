param([string]$VMName = 'ThemePack-Win11-26H2')
$ErrorActionPreference = 'Stop'
$log = Join-Path $PSScriptRoot 'set-static-memory.log'
Start-Transcript -Path $log -Force | Out-Null
try {
  Import-Module Hyper-V -ErrorAction Stop
  $vm = Get-VM -Name $VMName
  $cred = New-Object System.Management.Automation.PSCredential('labadmin', (ConvertTo-SecureString -String ((Get-Content 'D:\VMs\ThemePackLab\labadmin.credential' -Raw).Trim())))
  if ($vm.State -ne 'Off') {
    Write-Output "Shutting down guest cleanly (state=$($vm.State))..."
    try {
      Invoke-Command -VMName $VMName -Credential $cred -ScriptBlock { Stop-Computer -Force } -ErrorAction Stop | Out-Null
    } catch { Write-Output ("Stop-Computer call ended: " + $_.Exception.Message.Split("`n")[0]) }
    $deadline = (Get-Date).AddMinutes(3)
    while ((Get-VM -Name $VMName).State -ne 'Off' -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 2 }
    if ((Get-VM -Name $VMName).State -ne 'Off') { throw 'guest did not reach Off state after Stop-Computer' }
  }
  Write-Output 'Setting static 8GB memory (dynamic memory off)...'
  Set-VMMemory -VMName $VMName -DynamicMemoryEnabled $false -StartupBytes 8GB
  try {
    Write-Output 'Setting virtual display to 1920x1080...'
    Set-VMVideo -VMName $VMName -HorizontalResolution 1920 -VerticalResolution 1080 -ResolutionType Single -ErrorAction Stop
  } catch { Write-Output ("Set-VMVideo failed (kept 1024x768): " + $_.Exception.Message) }
  Start-VM -Name $VMName -ErrorAction Stop
  Write-Output ("Restarted VM at " + (Get-Date -Format o))
  Get-VMMemory -VMName $VMName | Select-Object DynamicMemoryEnabled, Startup, Minimum, Maximum | Format-List | Out-String | Write-Output

  # Wait until PowerShell Direct answers, up to 4 minutes.
  $isUp = $false
  $t0 = Get-Date
  while (((Get-Date) - $t0).TotalMinutes -lt 4) {
    Start-Sleep -Seconds 8
    try {
      $r = Invoke-Command -VMName $VMName -Credential $cred -ScriptBlock { (Get-CimInstance Win32_OperatingSystem).TotalVisibleMemorySize } -ErrorAction Stop
      if ($r) { $isUp = $true; Write-Output ("PS Direct is up; guest visible mem KB=" + $r); break }
    } catch { Write-Output ("PS Direct not ready yet: " + $_.Exception.Message.Split("`n")[0]) }
  }
  if (-not $isUp) { Write-Output 'PS Direct did not become ready in 4 minutes.' }
} catch {
  Write-Output ('ERROR: ' + ($_ | Out-String))
  exit 1
} finally { Stop-Transcript | Out-Null }
exit 0
