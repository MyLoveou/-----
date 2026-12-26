$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s1-restore-system-input-02'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$log = New-Object System.Collections.Generic.List[string]
function Log([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class Native14 {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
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
    Log "session=$((Get-Process -Id $PID).SessionId) rimeInstalled=$(Test-Path 'C:\Program Files\Rime') tsfInproc=$((Get-ItemProperty 'HKLM:\SOFTWARE\Classes\CLSID\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32' -ErrorAction SilentlyContinue).'(default)')"
    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'ThemePack S1 Typing Host'
    $form.Width = 960; $form.Height = 340; $form.StartPosition = 'Manual'; $form.Left = 120; $form.Top = 100; $form.TopMost = $true
    $tb = New-Object System.Windows.Forms.TextBox
    $tb.Multiline = $true; $tb.Dock = 'Fill'; $tb.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 16); $tb.AcceptsReturn = $true
    $form.Controls.Add($tb)
    $form.Show(); $form.Activate(); $tb.Focus() | Out-Null
    [Native14]::SetForegroundWindow($form.Handle) | Out-Null; Pump 400
    [Native14]::Click(600, 250); Pump 700
    [Native14]::keybd_event(0x10, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80; [Native14]::keybd_event(0x10, 0, 2, [UIntPtr]::Zero); Pump 600
    Log "after-shift-toggle foreground=$( [Native14]::FgTitle() )"
    Log "form focused foreground=$( [Native14]::FgTitle() )"
    Shot '01-focused.png'
    [System.Windows.Forms.SendKeys]::SendWait('nihao'); Pump 2500
    Log "after typing edit=[$($tb.Text)] foreground=$( [Native14]::FgTitle() )"
    Shot '02-custom-candidate.png'
    try { $mods = (Get-Process -Id $PID).Modules | Where-Object { $_.ModuleName -match 'weasel|rime' } | ForEach-Object { $_.FileName + ' (' + $_.ModuleMemorySize + ')' }; Log ("modules=" + ($mods -join ' | ')) } catch { Log "modules err: $($_.Exception.Message)" }
    [System.Windows.Forms.SendKeys]::SendWait(' '); Pump 1600
    Log "after space edit=[$($tb.Text)] foreground=$( [Native14]::FgTitle() )"
    Shot '03-after-space.png'
    $form.Close(); Pump 300
} catch { Log "ERROR: $($_.Exception.Message)"; if ($_.ScriptStackTrace) { Log $_.ScriptStackTrace } }
$log | Set-Content -LiteralPath (Join-Path $outDir 'typing-log.txt') -Encoding UTF8
$log
