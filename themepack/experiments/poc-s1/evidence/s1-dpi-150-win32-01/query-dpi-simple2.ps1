$ErrorActionPreference='Continue'
'AppliedDPI=' + (Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -ErrorAction SilentlyContinue).AppliedDPI
Get-ChildItem 'HKCU:\Control Panel\Desktop\PerMonitorSettings' -ErrorAction SilentlyContinue | ForEach-Object { $_.PSChildName + ': ' + (Get-ItemProperty $_.PSPath).DpiValue }
'explorer=' + (Get-Process explorer -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Id)
'boot=' + (Get-CimInstance Win32_OperatingSystem).LastBootUpTime
