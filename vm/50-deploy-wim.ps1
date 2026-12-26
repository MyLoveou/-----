param(
  [string]$VMName = 'ThemePack-Win11-26H2',
  [string]$Root = 'D:\VMs\ThemePackLab',
  [string]$Iso = 'D:\VMs\ThemePackLab\ISO\Windows11_Client_x64_zh-cn_26300_9457.iso',
  [int]$WimIndex = 4,
  [string]$Unattend = 'D:\VMs\ThemePackLab\ISO\answer\autounattend.xml'
)
$ErrorActionPreference = 'Stop'
$log = Join-Path $PSScriptRoot 'deploy-wim.log'
Start-Transcript -Path $log -Force | Out-Null
try {
  Import-Module Hyper-V -ErrorAction Stop
  $vm = Get-VM -Name $VMName -ErrorAction Stop
  if ($vm.State -ne 'Off') { Stop-VM -Name $VMName -TurnOff -Force -ErrorAction Stop; Start-Sleep -Seconds 2 }
  Write-Output "VM stopped/off. Starting offline image deployment $(Get-Date -Format o)"

  # Detach answer medium: its job is done by copying the unattended file into the image.
  Get-VMDvdDrive -VMName $VMName -ErrorAction SilentlyContinue | ForEach-Object {
    Remove-VMDvdDrive -VMName $VMName -ControllerNumber $_.ControllerNumber -ControllerLocation $_.ControllerLocation -ErrorAction SilentlyContinue
  }

  # Make the ISO visible on the host (read only).
  $di = Get-DiskImage -ImagePath $Iso -ErrorAction SilentlyContinue
  if (-not ($di -and $di.Attached)) { Mount-DiskImage -ImagePath $Iso -Access ReadOnly | Out-Null; Start-Sleep -Seconds 2 }
  $drive = (Get-DiskImage -ImagePath $Iso | Get-Volume).DriveLetter
  if (-not $drive) { throw 'ISO got no drive letter' }
  $wim = "${drive}:\sources\install.wim"
  if (-not (Test-Path $wim)) { throw "missing $wim" }
  Write-Output "WIM: $wim"

  $vhdx = (Get-VMHardDiskDrive -VMName $VMName | Select-Object -First 1).Path
  if (-not (Test-Path $vhdx)) { throw "VHDX missing: $vhdx" }
  $mounted = (Get-VHD -Path $vhdx -ErrorAction SilentlyContinue).Attached
  if (-not $mounted) { Mount-VHD -Path $vhdx -ErrorAction Stop; Start-Sleep -Seconds 2 }
  $vhdInfo = Get-VHD -Path $vhdx
  $diskNumber = $vhdInfo.DiskNumber
  Write-Output "VHDX mounted: $vhdx disk=$diskNumber attached=$($vhdInfo.Attached)"
  $disk = Get-Disk -Number $diskNumber -ErrorAction Stop
  Write-Output "Before: PartitionStyle=$($disk.PartitionStyle) OperationalStatus=$($disk.OperationalStatus) Size=$($disk.Size)"
  if ($disk.PartitionStyle -ne 'RAW') { throw "disk is not empty (PartitionStyle=$($disk.PartitionStyle)); refusing to wipe" }

  Set-Disk -Number $diskNumber -IsOffline $false
  Set-Disk -Number $diskNumber -IsReadOnly $false
  Initialize-Disk -Number $diskNumber -PartitionStyle GPT -Confirm:$false

  $efiGuid = '{c12a7328-f81f-11d2-ba4b-00a0c93ec93b}'
  $msrGuid = '{e3c9e316-0b5c-4db8-817d-f92df00215ae}'
  $efi = New-Partition -DiskNumber $diskNumber -Size 300MB -GptType $efiGuid -DriveLetter T
  $msr = New-Partition -DiskNumber $diskNumber -Size 16MB -GptType $msrGuid
  $win = New-Partition -DiskNumber $diskNumber -UseMaximumSize -DriveLetter W
  Start-Sleep -Seconds 2
  Format-Volume -Partition $efi -FileSystem FAT32 -NewFileSystemLabel 'System' -Confirm:$false -Force | Out-Null
  Format-Volume -Partition $win -FileSystem NTFS -NewFileSystemLabel 'Windows' -Confirm:$false -Force | Out-Null
  Write-Output 'Partitions created and formatted: EFI=T: Windows=W:'
  Get-Partition -DiskNumber $diskNumber | Select-Object PartitionNumber,Type,DriveLetter,Size | Format-Table -AutoSize | Out-String | Write-Output

  Write-Output "Applying WIM index $WimIndex to W:\ ..."
  $t0 = Get-Date
  & "$env:SystemRoot\System32\Dism.exe" /English /Apply-Image /ImageFile:$wim /Index:$WimIndex /ApplyDir:W:\ /NoRestart 2>&1 | Tee-Object -FilePath (Join-Path $PSScriptRoot 'dism-apply.log') | Write-Output
  if ($LASTEXITCODE -ne 0) { throw "DISM Apply-Image failed exit=$LASTEXITCODE" }
  Write-Output ("Apply-Image done in {0:N1} min" -f ((Get-Date)-$t0).TotalMinutes)

  # Put only specialize+oobeSystem passes into the installed image's Panther directory.
  $x = [xml](Get-Content -LiteralPath $Unattend -Raw -Encoding UTF8)
  $settings = @($x.unattend.settings | Where-Object { $_.pass -ne 'windowsPE' })
  $root = $x.unattend
  foreach ($s in @($root.settings)) { if ($s.pass -eq 'windowsPE') { [void]$root.RemoveChild($s) } }
  $panther = 'W:\Windows\Panther'
  New-Item -ItemType Directory -Force -Path $panther | Out-Null
  $x.Save((Join-Path $panther 'Unattend.xml'))
  New-Item -ItemType Directory -Force -Path 'W:\Windows\System32\Sysprep' | Out-Null
  Copy-Item -LiteralPath (Join-Path $panther 'Unattend.xml') -Destination 'W:\Windows\System32\Sysprep\Unattend.xml' -Force
  Write-Output 'Copied specialize/oobeSystem unattended file to Windows\Panther and Sysprep.'

  Write-Output 'Creating UEFI boot files with bcdboot...'
  & "$env:SystemRoot\System32\bcdboot.exe" W:\Windows /s T: /f UEFI /c 2>&1 | Tee-Object -FilePath (Join-Path $PSScriptRoot 'bcdboot.log') | Write-Output
  if ($LASTEXITCODE -ne 0) { throw "bcdboot failed exit=$LASTEXITCODE" }

  Dismount-VHD -Path $vhdx -ErrorAction Stop
  Dismount-DiskImage -ImagePath $Iso -ErrorAction SilentlyContinue | Out-Null
  Start-Sleep -Seconds 2

  $hdd = Get-VMHardDiskDrive -VMName $VMName | Select-Object -First 1
  Set-VMFirmware -VMName $VMName -EnableSecureBoot On -BootOrder @($hdd) -ErrorAction Stop
  Set-VM -Name $VMName -AutomaticCheckpointsEnabled $false -ErrorAction Stop
  Write-Output 'Boot order: hard disk only; secure boot on.'
  Start-VM -Name $VMName -ErrorAction Stop
  Set-Content -Encoding utf8 (Join-Path $PSScriptRoot 'offline-deploy-start.json') ([pscustomobject]@{ vm = $VMName; startedAt = (Get-Date).ToString('o'); wimIndex = $WimIndex; mode = 'dism-apply-wim'; unattend = $Unattend } | ConvertTo-Json)
  Write-Output "STARTED VM at $(Get-Date -Format o)"
} catch {
  Write-Output ('ERROR: ' + ($_ | Out-String))
  exit 1
} finally {
  Stop-Transcript | Out-Null
}
exit 0
