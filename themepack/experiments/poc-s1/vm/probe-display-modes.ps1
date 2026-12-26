$ErrorActionPreference='Continue'
Get-CimInstance Win32_VideoController | Select-Object Name,CurrentHorizontalResolution,CurrentVerticalResolution,VideoModeDescription | Format-List
try { Get-CimInstance CIM_VideoControllerResolution -ErrorAction Stop | Select-Object -First 5 HorizontalResolution,VerticalResolution | Format-Table } catch { 'resolution enum err: ' + $_.Exception.Message }
