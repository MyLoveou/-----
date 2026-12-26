$ErrorActionPreference = 'Continue'
$os = Get-CimInstance Win32_OperatingSystem
$cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$disp = Get-CimInstance Win32_VideoController | Select-Object Name,CurrentHorizontalResolution,CurrentVerticalResolution,DriverVersion
$lic = Get-CimInstance SoftwareLicensingProduct -ErrorAction SilentlyContinue | Where-Object { $_.PartialProductKey -and $_.Name -match 'Windows' } | Select-Object Name,LicenseStatus,LicenseStatusReason,PartialProductKey
$net = Get-NetIPConfiguration -ErrorAction SilentlyContinue | Where-Object { $_.IPv4Address } | Select-Object InterfaceAlias,@{n='IPv4';e={$_.IPv4Address.IPAddress}},@{n='Gateway';e={$_.IPv4DefaultGateway.NextHop}}
[pscustomobject]@{
  ComputerName = $env:COMPUTERNAME
  User = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
  OSTitle = $os.Caption
  Version = $cv.DisplayVersion
  Build = "$($cv.CurrentBuild).$($cv.UBR)"
  ProductName = $cv.ProductName
  EditionID = $cv.EditionID
  UptimeMinutes = [math]::Round(((Get-Date) - $os.LastBootUpTime).TotalMinutes,1)
  Processors = @($disp).Count
  VisibleRAMGB = [math]::Round($os.TotalVisibleMemorySize/1MB,2)
  FreeC_GB = [math]::Round((Get-PSDrive C).Free/1GB,2)
  Timezone = [TimeZoneInfo]::Local.Id
  ShowSeconds = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' -ErrorAction SilentlyContinue).ShowSecondsInSystemClock
  Licenses = @($lic | ForEach-Object { "$($_.Name) | status=$($_.LicenseStatus) | reason=$($_.LicenseStatusReason)" })
  Video = @($disp | ForEach-Object { "$($_.Name) $($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution) drv=$($_.DriverVersion)" })
  Network = @($net | ForEach-Object { "$($_.InterfaceAlias) $($_.IPv4) gw=$($_.Gateway)" })
  PendingReboot = (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending')
}
