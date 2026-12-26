$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s2-static-07'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class StaticCtrlNative {
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
}
"@
[StaticCtrlNative]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$log = New-Object System.Collections.Generic.List[string]
function L([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
function Shot([string]$name) {
    try {
        $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
        $bmp.Save((Join-Path $outDir $name), [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose(); L "shot $name"
    } catch { L "shot $name ERROR $($_.Exception.Message)" }
}
function RegWallpaper { return (Get-ItemProperty 'HKCU:\Control Panel\Desktop' -ErrorAction SilentlyContinue).WallPaper }
try {
    Get-Process OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1500
    L "registry wallpaper before=$(RegWallpaper)"
    Shot '01-baseline.png'
    $hostExe = 'C:\ThemePack\s2\host\ThemePack.S2Host.exe'
    $p1 = Start-Process -FilePath $hostExe -ArgumentList @('--static-set','C:\ThemePack\s2\test-pattern.png','--state-dir',$outDir) -PassThru -Wait
    L "static-set exit=$($p1.ExitCode)"
    Start-Sleep -Milliseconds 1800
    L "registry wallpaper after-set=$(RegWallpaper)"
    Shot '02-static-set.png'
    $p2 = Start-Process -FilePath $hostExe -ArgumentList @('--static-restore','--state-dir',$outDir) -PassThru -Wait
    L "static-restore exit=$($p2.ExitCode)"
    Start-Sleep -Milliseconds 1800
    L "registry wallpaper after-restore=$(RegWallpaper)"
    Shot '03-restored.png'
} catch { L "ERROR: $($_.Exception.Message)"; L $_.ScriptStackTrace }
$log | Set-Content -LiteralPath (Join-Path $outDir 'controller-static-log.txt') -Encoding UTF8
$log
