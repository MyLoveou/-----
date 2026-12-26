$ErrorActionPreference='Continue'
'--- files'; Get-ChildItem 'C:\Program Files\Rime\weasel-0.18.0' -ErrorAction SilentlyContinue | Select-Object Name,Length | Format-Table -AutoSize
'--- data count'; (Get-ChildItem 'C:\Program Files\Rime\weasel-0.18.0\data' -Recurse -File -ErrorAction SilentlyContinue | Measure-Object).Count
'--- reg 64'; Get-ItemProperty 'HKLM:\Software\Rime\Weasel' -ErrorAction SilentlyContinue | Format-List
'--- reg 32'; Get-ItemProperty 'HKLM:\Software\WOW6432Node\Rime\Weasel' -ErrorAction SilentlyContinue | Format-List
'--- user rime'; Get-ChildItem "$env:APPDATA\Rime" -ErrorAction SilentlyContinue | Select-Object Name,Length
'--- langlist'; Get-WinUserLanguageList | Select-Object LanguageTag,InputMethodTips | Format-List
'--- TIP subkeys'; Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\CTF\TIP' -ErrorAction SilentlyContinue | Select-Object -First 10 PSChildName
'--- CLSID weasel'; Get-ChildItem 'HKLM:\SOFTWARE\Classes\CLSID' -ErrorAction SilentlyContinue | Where-Object { $_.GetValue('') -match 'Weasel|小狼毫' } | Select-Object PSChildName,@{n='N';e={$_.GetValue('')}} | Format-Table -AutoSize
'--- WeaselServer'; Get-Process WeaselServer -ErrorAction SilentlyContinue | Select-Object Id,Path,StartTime | Format-Table -AutoSize
