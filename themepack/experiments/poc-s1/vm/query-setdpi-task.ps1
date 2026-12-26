$ErrorActionPreference='Continue'
& schtasks.exe /query /tn 'TP-S1-SetDPI150' /v /fo list 2>&1 | Select-String -Pattern 'Status|状态|Last Run|上次运行|Last Result|上次结果' | ForEach-Object { $_.Line.Trim() }
