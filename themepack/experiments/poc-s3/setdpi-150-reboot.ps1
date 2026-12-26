$ErrorActionPreference='Continue'
$sf = Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\ScaleFactors' -ErrorAction SilentlyContinue | Select-Object -First 1
$pm = "HKCU:\Control Panel\Desktop\PerMonitorSettings\$($sf.PSChildName)"
New-Item -Path $pm -Force | Out-Null
Set-ItemProperty -LiteralPath $pm -Name DpiValue -Value 2 -Type DWord
'set DpiValue=2'
& shutdown.exe /r /t 0 /f
