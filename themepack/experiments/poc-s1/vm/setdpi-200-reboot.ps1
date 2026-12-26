$ErrorActionPreference='Continue'
$pf='HKCU:\Control Panel\Desktop\PerMonitorSettings\MSH062E0_00_07DB_C6^182FDC0875F0A76803E4A9848A8C1EA7'
Set-ItemProperty -LiteralPath $pf -Name DpiValue -Value 5 -Type DWord
'DpiValue now=' + (Get-ItemProperty -LiteralPath $pf).DpiValue
& shutdown.exe /r /t 0 /f
