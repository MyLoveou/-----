$ErrorActionPreference='Continue'
query session 2>&1
'--- user procs'; Get-Process explorer,powershell -ErrorAction SilentlyContinue | Select-Object Name,Id,SessionId,StartTime | Format-Table -AutoSize
