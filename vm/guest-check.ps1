param([string]$VMName = 'ThemePack-Win11-26H2')
$ErrorActionPreference = 'Continue'
$log = Join-Path $PSScriptRoot 'guest-check.txt'
try { Start-Transcript -Path $log -Force | Out-Null } catch {}
Import-Module Hyper-V
$credFile = 'D:\VMs\ThemePackLab\labadmin.credential'
$sec = ConvertTo-SecureString -String ((Get-Content $credFile -Raw).Trim())
$cred = New-Object System.Management.Automation.PSCredential('labadmin', $sec)
try {
  Invoke-Command -VMName $VMName -Credential $cred -ScriptBlock {
    $os = Get-CimInstance Win32_OperatingSystem
    $boot = $os.LastBootUpTime
    $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
    [pscustomobject]@{
      ComputerName = $env:COMPUTERNAME
      User = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
      Caption = $os.Caption; Version = $os.Version; Build = $os.BuildNumber
      UptimeMinutes = [math]::Round(((Get-Date) - $boot).TotalMinutes,1)
      CPUs = $cpu.NumberOfLogicalProcessors
      RAMGB = [math]::Round($os.TotalVisibleMemorySize/1MB,1)
      FreeGB = [math]::Round((Get-PSDrive C).Free/1GB,2)
      TimeZone = [TimeZoneInfo]::Local.Id
      IsAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
      PendingReboot = (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending')
    }
  } -ErrorAction Stop | Format-List | Out-String | Write-Output
} catch { Write-Output ('PSDirect ERROR: ' + ($_ | Out-String)) }
try { Stop-Transcript | Out-Null } catch {}
