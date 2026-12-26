Import-Module Hyper-V
try {
  Stop-VM -Name 'ThemePack-Win11-26H2' -TurnOff -Force -ErrorAction Stop
  $iso='D:\VMs\ThemePackLab\ISO\Windows11_Client_x64_zh-cn_26300_9457.iso'
  $di=Get-DiskImage -ImagePath $iso -ErrorAction SilentlyContinue
  if($di -and $di.Attached){ Dismount-DiskImage -ImagePath $iso -ErrorAction SilentlyContinue; 'host ISO dismounted' }
  Get-VMDvdDrive -VMName 'ThemePack-Win11-26H2' | Where-Object { $_.Path -like '*ThemePackLab-answer.iso' } | ForEach-Object { Remove-VMDvdDrive -VMName 'ThemePack-Win11-26H2' -ControllerNumber $_.ControllerNumber -ControllerLocation $_.ControllerLocation -ErrorAction SilentlyContinue; 'answer ISO detached' }
  $hdd=Get-VMHardDiskDrive -VMName 'ThemePack-Win11-26H2' | Select-Object -First 1
  $osdvd=Get-VMDvdDrive -VMName 'ThemePack-Win11-26H2' | Where-Object Path -eq $iso | Select-Object -First 1
  Set-VMFirmware -VMName 'ThemePack-Win11-26H2' -EnableSecureBoot On -BootOrder @($osdvd,$hdd) -ErrorAction Stop
  Start-VM -Name 'ThemePack-Win11-26H2' -ErrorAction Stop
  Get-VMFirmware -VMName 'ThemePack-Win11-26H2' | Select-Object SecureBoot,SecureBootTemplate | Format-List
  'started again'
} catch { 'ERROR: ' + $_.Exception.Message }
