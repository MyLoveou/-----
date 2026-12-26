$ErrorActionPreference='Continue'
foreach($g in @('{C2CF3110-460E-4FC1-B9D0-8A1C9A0C9C7B}','{B92B56A9-8B55-4E14-9A89-0199BBB6F93B}')){
  $p="HKLM:\SOFTWARE\Classes\CLSID\$g"; $q="HKLM:\SOFTWARE\Classes\Interface\$g"
  $g + ' CLSID=' + (Test-Path $p) + ' Interface=' + (Test-Path $q)
  if(Test-Path $p){ (Get-ItemProperty $p).'(default)'; Get-ChildItem $p | Select-Object -ExpandProperty PSChildName }
}
(Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{C2CF3110-460E-4FC1-B9D0-8A1C9A0C9C7B}\InprocServer32' -ErrorAction SilentlyContinue).'(default)'
