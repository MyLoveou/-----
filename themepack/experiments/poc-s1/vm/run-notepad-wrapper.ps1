$ErrorActionPreference='Continue'
$out='C:\ThemePack\evidence\notepad-wrapper.log'
try { & 'C:\ThemePack\hosts\host-notepad-typing.ps1' *> $out } catch { ('ERR: ' + $_.Exception.Message + "`n" + $_.ScriptStackTrace) | Add-Content -LiteralPath $out -Encoding UTF8 }
