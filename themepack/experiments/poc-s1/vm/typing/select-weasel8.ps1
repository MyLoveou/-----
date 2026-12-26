$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s1-select-weasel-ui-08'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$log = New-Object System.Collections.Generic.List[string]
function Log([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class NSW8 {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int n);
    public static string FgTitle() { var b = new StringBuilder(512); GetWindowText(GetForegroundWindow(), b, 512); return b.ToString(); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(180); mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(100); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
}
"@ -ErrorAction Stop
function Shot([string]$name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save((Join-Path $outDir $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose(); Log "shot $name ok"
}
Log "session=$((Get-Process -Id $PID).SessionId)"
Get-Process OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 1200
Log "after kill OneDrive foreground=$( [NSW8]::FgTitle() )"
[NSW8]::Click(1752, 1051); Start-Sleep -Milliseconds 1100
Log "menu foreground=$( [NSW8]::FgTitle() )"; Shot '01-menu.png'
# Click the 小狼毫 row in the keyboard-layout flyout (guest 1920x1080; menu at ~1548..1910 x, row ~870..920 y).
[NSW8]::Click(1600, 940); Start-Sleep -Milliseconds 1300
Log "selected foreground=$( [NSW8]::FgTitle() )"; Shot '02-after-select.png'
[System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 300
Shot '03-after-esc.png'
$log | Set-Content -LiteralPath (Join-Path $outDir 'log.txt') -Encoding UTF8
$log
