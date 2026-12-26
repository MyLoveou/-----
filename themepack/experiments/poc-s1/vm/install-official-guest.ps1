$ErrorActionPreference = 'Continue'
$installer = 'C:\ThemePack\weasel-0.18.0.0-installer.exe'
'--- installer exists: ' + (Test-Path -LiteralPath $installer)
$p = Start-Process -FilePath $installer -ArgumentList '/S' -Wait -PassThru
'installer exit: ' + $p.ExitCode
Start-Sleep -Seconds 8
'--- HKLM Software\Rime\Weasel'
Get-ItemProperty 'HKLM:\Software\Rime\Weasel' -ErrorAction SilentlyContinue | Select-Object InstallDir,RimeUserDir,InstallType,Version | Format-List
'--- directories'
foreach ($d in @('C:\Program Files\Rime','C:\Program Files (x86)\Rime')) { if (Test-Path $d) { Get-ChildItem $d -Recurse -Depth 2 -ErrorAction SilentlyContinue | Select-Object FullName,Length | Format-Table -AutoSize } }
'--- processes'
Get-Process WeaselServer,WeaselDeployer,weasel* -ErrorAction SilentlyContinue | Select-Object Name,Id,Path | Format-Table -AutoSize
'--- TIP registry keys'
Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\CTF\TIP' -ErrorAction SilentlyContinue | Select-Object -First 8 PSChildName
Get-ChildItem 'HKLM:\SOFTWARE\Classes\CLSID' -ErrorAction SilentlyContinue | Where-Object { $_.GetValue('') -match 'Weasel|小狼毫' } | Select-Object PSChildName,@{n='Name';e={$_.GetValue('')}} | Format-Table -AutoSize
'--- current user language list'
Get-WinUserLanguageList | Select-Object LanguageTag,InputMethodTips | Format-List
