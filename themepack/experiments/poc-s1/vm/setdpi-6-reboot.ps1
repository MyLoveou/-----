$ErrorActionPreference='Continue'
$sf = Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\ScaleFactors' -ErrorAction SilentlyContinue | Select-Object -First 1
$id = $sf.PSChildName
$pm = "HKCU:\Control Panel\Desktop\PerMonitorSettings\$id"
New-Item -Path $pm -Force | Out-Null
Set-ItemProperty -LiteralPath $pm -Name DpiValue -Value 6 -Type DWord
'set DpiValue=6 at ' + $pm
& shutdown.exe /r /t 0 /f
