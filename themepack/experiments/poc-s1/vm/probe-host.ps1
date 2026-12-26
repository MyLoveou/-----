$ErrorActionPreference='Continue'
Get-Process | Where-Object { $_.Name -match 'S1TestHost|S1TypingHost|Weasel|notepad' } | Select-Object Name,Id,SessionId,MainWindowTitle,MainWindowHandle,Path | Format-Table -AutoSize
'--- event log app errors'
Get-WinEvent -FilterHashtable @{LogName='Application'; StartTime=(Get-Date).AddMinutes(-10); Level=2} -MaxEvents 8 -ErrorAction SilentlyContinue | Select-Object TimeCreated,ProviderName,Message | Format-List
