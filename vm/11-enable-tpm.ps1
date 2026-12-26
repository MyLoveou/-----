param([string]$VMName = 'ThemePack-Win11-26H2')
$ErrorActionPreference = 'Stop'
$log = Join-Path $PSScriptRoot 'enable-tpm.log'
Start-Transcript -Path $log -Force | Out-Null
try {
  Import-Module Hyper-V
  Import-Module HgsClient -ErrorAction Stop
  $guardianName = 'ThemePackLabGuardian'
  $g = Get-HgsGuardian -Name $guardianName -ErrorAction SilentlyContinue
  if (-not $g) {
    Write-Output 'Creating local HGS guardian (self-signed certs; local lab only)...'
    $g = New-HgsGuardian -Name $guardianName -GenerateCertificates -ErrorAction Stop
  } else { Write-Output 'Reusing existing HGS guardian.' }
  $kp = New-HgsKeyProtector -Guardian $g -Owner $g -AllowUntrustedRoot -ErrorAction Stop
  Set-VMKeyProtector -VMName $VMName -KeyProtector $kp.RawData -ErrorAction Stop
  Write-Output 'Key protector set.'
  Enable-VMTPM -VMName $VMName -ErrorAction Stop
  Write-Output 'VMTPM enabled.'
  $sec = Get-VMSecurity -VMName $VMName
  $sec | Format-List | Out-String | Write-Output
} catch {
  Write-Output "ERROR: $($_ | Out-String)"
  exit 1
} finally {
  Stop-Transcript | Out-Null
}
