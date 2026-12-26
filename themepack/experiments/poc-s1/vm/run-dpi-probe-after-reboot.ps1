$ErrorActionPreference='Continue'
& schtasks.exe /run /tn 'TP-S1-DPIProbe' 2>&1
Start-Sleep -Seconds 10
if (Test-Path 'C:\ThemePack\evidence\s1-dpi-probe-after.txt') { Get-Content 'C:\ThemePack\evidence\s1-dpi-probe-after.txt' -Raw } else { 'no probe log' }
