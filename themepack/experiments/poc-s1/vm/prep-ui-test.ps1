$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path 'C:\ThemePack\evidence\s1-custom-ui-01' | Out-Null
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\PushNotifications' -Name ToastEnabled -Value 0 -ErrorAction SilentlyContinue
Get-Process OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
'toast disabled; OneDrive/SystemSettings stopped'
