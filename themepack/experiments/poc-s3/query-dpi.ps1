'AppliedDPI=' + (Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -ErrorAction SilentlyContinue).AppliedDPI
'explorer=' + (Get-Process explorer -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Id)
