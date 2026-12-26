$ErrorActionPreference='Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence' | Out-Null
'evidence dir ready'
Get-ChildItem 'C:\ThemePack' | Select-Object Name
