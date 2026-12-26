$ErrorActionPreference='Continue'
'--- PerMonitorSettings'; Get-ChildItem 'HKCU:\Control Panel\Desktop\PerMonitorSettings' -ErrorAction SilentlyContinue | ForEach-Object { $p=Get-ItemProperty $_.PSPath; "$($_.PSChildName): DpiValue=$($p.DpiValue)" }
'--- ScaleFactors'; Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\ScaleFactors' -ErrorAction SilentlyContinue | ForEach-Object { $p=Get-ItemProperty $_.PSPath; "$($_.PSChildName): DpiValue=$($p.DpiValue)" }
'--- explorer'; Get-Process explorer -ErrorAction SilentlyContinue | Select-Object Id,SessionId,StartTime | Format-Table -AutoSize
'--- SetDPI get/help'; & 'C:\ThemePack\tools\SetDPI.exe' get 2>&1; & 'C:\ThemePack\tools\SetDPI.exe' 2>&1 | Select-Object -First 10
'--- sessions'; query session 2>&1
