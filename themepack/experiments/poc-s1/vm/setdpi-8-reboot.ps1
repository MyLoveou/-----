$ErrorActionPreference='Continue'
$sf = Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\ScaleFactors' -ErrorAction SilentlyContinue | Select-Object -First 1
$pm = "HKCU:\Control Panel\Desktop\PerMonitorSettings\$($sf.PSChildName)"
Set-ItemProperty -LiteralPath $pm -Name DpiValue -Value 8 -Type DWord
'set DpiValue=8'
& shutdown.exe /r /t 0 /f
