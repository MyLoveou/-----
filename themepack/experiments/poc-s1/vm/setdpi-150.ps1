$ErrorActionPreference = 'Continue'
$out = 'C:\ThemePack\evidence\s1-dpi-150-setup.txt'
'time=' + (Get-Date -Format o) | Set-Content -LiteralPath $out -Encoding UTF8
'before AppliedDPI=' + (Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -ErrorAction SilentlyContinue).AppliedDPI | Add-Content -LiteralPath $out -Encoding UTF8
& 'C:\ThemePack\tools\SetDPI.exe' 150 /e 2>&1 | Add-Content -LiteralPath $out -Encoding UTF8
Start-Sleep -Seconds 8
'after AppliedDPI=' + (Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -ErrorAction SilentlyContinue).AppliedDPI | Add-Content -LiteralPath $out -Encoding UTF8
'get=' + (& 'C:\ThemePack\tools\SetDPI.exe' get 2>&1) | Add-Content -LiteralPath $out -Encoding UTF8
Get-Content -LiteralPath $out -Raw
