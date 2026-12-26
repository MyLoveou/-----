$ErrorActionPreference='Continue'
'--- winlogon'; Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon' -ErrorAction SilentlyContinue | Select-Object AutoAdminLogon,DefaultUserName,DefaultDomainName,ForceAutoLogon | Format-List
'--- sessions'; query session 2>&1
'--- explorer'; Get-Process explorer -ErrorAction SilentlyContinue | Select-Object Id,SessionId | Format-Table -AutoSize
