$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s1-server-our-build-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$env:THEMEPACK_S1_THEME = 'C:\ThemePack\themes\aurora-dark.json'
$env:THEMEPACK_S1_UI_LOG = Join-Path $outDir 'panel.log'
if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Remove-Item -LiteralPath $env:THEMEPACK_S1_UI_LOG -Force }
$log = New-Object System.Collections.Generic.List[string]
function Log([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class Native12 {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static string FgTitle() { var b = new StringBuilder(512); GetWindowText(GetForegroundWindow(), b, 512); return b.ToString(); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(150); mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(80); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
}
"@ -ErrorAction Stop
function Shot([string]$name) {
    try {
        $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
        $bmp.Save((Join-Path $outDir $name), [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose(); Log "shot $name ok"
    } catch { Log "shot $name error $($_.Exception.Message)" }
}
function Pump([int]$ms) { $end = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $end) { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 30 } }
try {
    Log "session=$((Get-Process -Id $PID).SessionId) theme=$env:THEMEPACK_S1_THEME ui_log=$env:THEMEPACK_S1_UI_LOG"
    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'ThemePack S1 Typing Host'
    $form.Width = 960; $form.Height = 340; $form.StartPosition = 'Manual'; $form.Left = 120; $form.Top = 100; $form.TopMost = $true
    $tb = New-Object System.Windows.Forms.TextBox
    $tb.Multiline = $true; $tb.Dock = 'Fill'; $tb.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 16); $tb.AcceptsReturn = $true
    $form.Controls.Add($tb)
    $form.Show(); $form.Activate(); $tb.Focus() | Out-Null
    [Native12]::SetForegroundWindow($form.Handle) | Out-Null; Pump 400
    [Native12]::Click(600, 250); Pump 700
    Log "form focused foreground=$( [Native12]::FgTitle() )"
    Shot '01-focused.png'
    [System.Windows.Forms.SendKeys]::SendWait('nihao'); Pump 2500
    Log "after typing edit=[$($tb.Text)] foreground=$( [Native12]::FgTitle() )"
    Shot '02-custom-candidate.png'
    try { $mods = (Get-Process -Id $PID).Modules | Where-Object { $_.ModuleName -match 'weasel|rime' } | ForEach-Object { $_.FileName + ' (' + $_.ModuleMemorySize + ')' }; Log ("modules=" + ($mods -join ' | ')) } catch { Log "modules err: $($_.Exception.Message)" }
    if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-before-space:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 8 | ForEach-Object { Log "  $_" } } else { Log 'panel.log MISSING before space' }
    [System.Windows.Forms.SendKeys]::SendWait(' '); Pump 1600
    Log "after space edit=[$($tb.Text)] foreground=$( [Native12]::FgTitle() )"
    Shot '03-after-space.png'
    $form.Close(); Pump 300
    if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-final:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 12 | ForEach-Object { Log "  $_" } } else { Log 'panel.log MISSING final' }
} catch { Log "ERROR: $($_.Exception.Message)"; if ($_.ScriptStackTrace) { Log $_.ScriptStackTrace } }
$log | Set-Content -LiteralPath (Join-Path $outDir 'typing-log.txt') -Encoding UTF8
$log
