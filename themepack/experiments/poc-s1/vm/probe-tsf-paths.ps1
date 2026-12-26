$ErrorActionPreference='Continue'
foreach ($f in @('C:\Program Files\Rime\weasel-0.18.0\weaselx64.dll','C:\Program Files\Rime\weasel-0.18.0\weasel.dll','C:\Windows\System32\weasel.dll','C:\Windows\SysWOW64\weasel.dll','C:\Windows\System32\weaselx64.dll')) {
  if (Test-Path -LiteralPath $f) { $fi=Get-Item -LiteralPath $f; $h=(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash; "$f size=$($fi.Length) sha=$($h.Substring(0,16)) ver=$($fi.VersionInfo.FileVersion)" } else { "$f MISSING" }
}
'--- registry 64'; Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue | Select-Object '(default)' | Format-List
'--- registry 32'; Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue | Select-Object '(default)' | Format-List
'--- installed file hashes now'; Get-FileHash 'C:\Program Files\Rime\weasel-0.18.0\weaselx64.dll','C:\Program Files\Rime\weasel-0.18.0\weaselx64.official.dll' -Algorithm SHA256 | Select-Object Hash,Path | Format-Table -AutoSize
