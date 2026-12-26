$ErrorActionPreference = 'Continue'
$log = Join-Path $PSScriptRoot 'probe-hyperv.log'
"== elevated probe $(Get-Date -Format o) ==" | Set-Content -Encoding utf8 $log
"whoami: $(whoami)" | Add-Content -Encoding utf8 $log
"admin: " + ((New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) | Add-Content -Encoding utf8 $log
try {
  '--- Get-VM' | Add-Content -Encoding utf8 $log
  Get-VM -ErrorAction Stop | Select-Object Name, State, Generation, ProcessorCount, MemoryAssigned, MemoryStartup, Notes, Path | Format-List | Out-String | Add-Content -Encoding utf8 $log
} catch { "Get-VM error: $_" | Add-Content -Encoding utf8 $log }
try {
  '--- Get-VMSwitch' | Add-Content -Encoding utf8 $log
  Get-VMSwitch -ErrorAction Stop | Select-Object Name, SwitchType, NetAdapterInterfaceDescription, AllowManagementOS | Format-List | Out-String | Add-Content -Encoding utf8 $log
} catch { "Get-VMSwitch error: $_" | Add-Content -Encoding utf8 $log }
try {
  '--- Get-VMHost' | Add-Content -Encoding utf8 $log
  Get-VMHost -ErrorAction Stop | Select-Object Name, ComputerName, VirtualMachinePath, VirtualHardDiskPath, LogicalProcessorCount, MemoryCapacity, MajorVersion, MinorVersion, BuildNumber | Format-List | Out-String | Add-Content -Encoding utf8 $log
} catch { "Get-VMHost error: $_" | Add-Content -Encoding utf8 $log }
try {
  '--- available Hyper-V module commands' | Add-Content -Encoding utf8 $log
  Get-Command -Module Hyper-V -ErrorAction Stop | Select-Object -ExpandProperty Name | Add-Content -Encoding utf8 $log
} catch { "Get-Command error: $_" | Add-Content -Encoding utf8 $log }
try {
  '--- feature state' | Add-Content -Encoding utf8 $log
  Get-WindowsOptionalFeature -Online -FeatureName Microsoft-Hyper-V-All -ErrorAction Stop | Select-Object FeatureName, State | Format-List | Out-String | Add-Content -Encoding utf8 $log
  Get-WindowsOptionalFeature -Online -FeatureName VirtualMachinePlatform -ErrorAction Stop | Select-Object FeatureName, State | Format-List | Out-String | Add-Content -Encoding utf8 $log
} catch { "feature query error: $_" | Add-Content -Encoding utf8 $log }
try {
  '--- existing vhdx' | Add-Content -Encoding utf8 $log
  Get-ChildItem -Path 'C:\Users\Public\Documents\Hyper-V','C:\ProgramData\Microsoft\Windows\Hyper-V','D:\Hyper-V','D:\vm' -ErrorAction SilentlyContinue | Select-Object FullName, Length | Format-Table -AutoSize | Out-String | Add-Content -Encoding utf8 $log
} catch { "dir error: $_" | Add-Content -Encoding utf8 $log }
try {
  '--- iso/search' | Add-Content -Encoding utf8 $log
  Get-ChildItem -Path D:\,'C:\Users\cwt\Downloads' -Filter '*.iso' -ErrorAction SilentlyContinue | Select-Object FullName, Length, LastWriteTime | Format-Table -AutoSize | Out-String | Add-Content -Encoding utf8 $log
} catch { "iso search error: $_" | Add-Content -Encoding utf8 $log }
try {
  '--- dism winsxs/installed image info' | Add-Content -Encoding utf8 $log
  Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' | Select-Object ProductName, DisplayVersion, CurrentBuild, UBR, EditionID, InstallDate | Format-List | Out-String | Add-Content -Encoding utf8 $log
} catch { "version error: $_" | Add-Content -Encoding utf8 $log }
'== done ==' | Add-Content -Encoding utf8 $log
