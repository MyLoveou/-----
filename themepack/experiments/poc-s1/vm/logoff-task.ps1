$ErrorActionPreference='Continue'
& schtasks.exe /create /tn 'TP-S1-Logoff' /tr 'shutdown.exe /l' /sc once /st 23:59 /ru 'THEMEPACKLAB\labadmin' /rl HIGHEST /it /f 2>&1 | Out-Null
& schtasks.exe /run /tn 'TP-S1-Logoff' 2>&1
'launched'
