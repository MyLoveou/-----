New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence\s1-dpi-150-win32-01' | Out-Null
Move-Item 'C:\ThemePack\evidence\s1-dpi-150-desktop.png','C:\ThemePack\evidence\s1-dpi-150-desktop.txt' -Destination 'C:\ThemePack\evidence\s1-dpi-150-win32-01' -Force
'ok'
