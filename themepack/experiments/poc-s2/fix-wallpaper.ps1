$ErrorActionPreference='Continue'
Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices;
public static class FixWall { [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint b, string c, uint d); }
"@
$p='C:\Windows\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\DesktopSpotlight\Assets\Images\image_1.jpg'
Set-ItemProperty 'HKCU:\Control Panel\Desktop' -Name WallPaper -Value $p
[FixWall]::SystemParametersInfo(0x14,0,$p,3)
'restored wallpaper=' + (Get-ItemProperty 'HKCU:\Control Panel\Desktop').WallPaper
