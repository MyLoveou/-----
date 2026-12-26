$ErrorActionPreference = 'Continue'
$out = 'C:\ThemePack\evidence\s1-dpi-registry-setup.txt'
"time=$(Get-Date -Format o)" | Set-Content -LiteralPath $out -Encoding UTF8
$sf = Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\ScaleFactors' -ErrorAction SilentlyContinue | Select-Object -First 1
$id = $sf.PSChildName
"monitor-id=$id" | Add-Content -LiteralPath $out -Encoding UTF8
$pm = "HKCU:\Control Panel\Desktop\PerMonitorSettings\$id"
New-Item -Path $pm -Force | Out-Null
Set-ItemProperty -LiteralPath $pm -Name DpiValue -Value 2 -Type DWord
"set DpiValue=2 at $pm" | Add-Content -LiteralPath $out -Encoding UTF8
Get-Process explorer -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2
Start-Process explorer.exe
Start-Sleep -Seconds 8
"appliedDPI=$((Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -ErrorAction SilentlyContinue).AppliedDPI)" | Add-Content -LiteralPath $out -Encoding UTF8
"explorer=$(Get-Process explorer -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Id)" | Add-Content -LiteralPath $out -Encoding UTF8
Get-Content -LiteralPath $out -Raw
