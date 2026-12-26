$ErrorActionPreference='Continue'
'--- quser'; & quser 2>&1
'--- sessions'; & query session 2>&1
'--- explorer'; Get-Process explorer -ErrorAction SilentlyContinue | Select-Object Id,SessionId,MainWindowTitle | Format-Table -AutoSize
'--- active console session'; (Get-CimInstance Win32_ComputerSystem).UserName
'--- default input profile'; Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\CTF\TIP\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}' -ErrorAction SilentlyContinue | Select-Object -First 5 PSChildName
Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\CTF\TIP\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}' -Recurse -ErrorAction SilentlyContinue | Select-Object -First 15 PSChildName
'--- language profile ps1'; Get-Content 'C:\Program Files\Rime\weasel-0.18.0\WeaselLanguageProfile.ps1' -TotalCount 60
