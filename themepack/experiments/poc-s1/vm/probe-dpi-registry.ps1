$ErrorActionPreference='Continue'
'--- PerMonitorSettings'; Get-ChildItem 'HKCU:\Control Panel\Desktop\PerMonitorSettings' -ErrorAction SilentlyContinue | ForEach-Object { $p=Get-ItemProperty $_.PSPath; "$($_.PSChildName): DpiValue=$($p.DpiValue)"; $p.PSObject.Properties | Where-Object { $_.Name -notmatch '^PS' } | ForEach-Object { "   $($_.Name)=$($_.Value)" } }
'--- WindowMetrics'; Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -ErrorAction SilentlyContinue | Select-Object AppliedDPI,AppliedDPIEx | Format-List
'--- Desktop'; Get-ItemProperty 'HKCU:\Control Panel\Desktop' -ErrorAction SilentlyContinue | Select-Object LogPixels,Win8DpiScaling,DesktopDPIOverride | Format-List
'--- display'; Get-CimInstance Win32_VideoController | Select-Object Name,CurrentHorizontalResolution,CurrentVerticalResolution | Format-Table -AutoSize
'--- ScaleFactors'; Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\ScaleFactors' -ErrorAction SilentlyContinue | ForEach-Object { $p=Get-ItemProperty $_.PSPath; "$($_.PSChildName): $($p.PSObject.Properties | Where-Object {$_.Name -notmatch '^PS'} | ForEach-Object { $_.Name + '=' + $_.Value } )" }
'--- current session DPI via read of AppliedDPI (user)'; (Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -ErrorAction SilentlyContinue).AppliedDPI
