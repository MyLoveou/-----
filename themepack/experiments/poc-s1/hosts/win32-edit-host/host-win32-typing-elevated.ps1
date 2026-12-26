$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s1-host-matrix-admin-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$env:THEMEPACK_S1_THEME = 'C:\ThemePack\themes\aurora-dark.json'
$env:THEMEPACK_S1_UI_LOG = Join-Path $outDir 'panel.log'
$env:THEMEPACK_HOST_HWND_FILE = Join-Path $outDir 'host-hwnd.txt'
$env:THEMEPACK_HOST_TEXT_FILE = Join-Path $outDir 'host-text.txt'
if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Remove-Item -LiteralPath $env:THEMEPACK_S1_UI_LOG -Force }
$log = New-Object System.Collections.Generic.List[string]
function Log([string]$s) { $log.Add("$(Get-Date -Format o) $s") }
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class NativeHostAdmin {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    public static string FgTitle() { var b = new StringBuilder(512); GetWindowText(GetForegroundWindow(), b, 512); return b.ToString(); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(180); mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(90); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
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
function Snapshot([string]$tag) {
    if ($script:hostMain -eq [IntPtr]::Zero) { Log "$tag snapshot: no hwnd"; return '' }
    [NativeHostAdmin]::SendMessage($script:hostMain, 0x8001, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Start-Sleep -Milliseconds 200
    if (Test-Path -LiteralPath $env:THEMEPACK_HOST_TEXT_FILE) { return (Get-Content -LiteralPath $env:THEMEPACK_HOST_TEXT_FILE -Raw -Encoding UTF8) }
    return ''
}
$script:hostMain = [IntPtr]::Zero
try {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $isAdmin = (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    $groups = (& whoami.exe /groups 2>&1) -join ' '
    Log "controller user=$($id.Name) admin=$isAdmin highIntegrity=$($groups -match 'S-1-16-12288') hostPidToBe=$((Get-Process -Id $PID).Id)"
    $exe = 'C:\ThemePack\hosts\ThemePack.S1.Win32Host.exe'
    $hostProc = Start-Process -FilePath $exe -PassThru
    Log "session=$((Get-Process -Id $PID).SessionId) hostPid=$($hostProc.Id) exe=$exe"
    for ($i = 0; $i -lt 50; $i++) { if (Test-Path -LiteralPath $env:THEMEPACK_HOST_HWND_FILE) { break }; Start-Sleep -Milliseconds 100 }
    $info = Get-Content -LiteralPath $env:THEMEPACK_HOST_HWND_FILE -Raw
    Log "host-info: $($info -replace "`r?`n", ' ')"
    $mainVal = [uint64](($info -split "`n" | Where-Object { $_ -like 'main=*' }) -replace 'main=', '')
    $script:hostMain = [IntPtr][int64]$mainVal
    [NativeHostAdmin]::ShowWindow($script:hostMain, 9) | Out-Null
    [NativeHostAdmin]::SetForegroundWindow($script:hostMain) | Out-Null
    Pump 500
    [NativeHostAdmin]::Click(400, 220); Pump 600
    Log "form focused foreground=$( [NativeHostAdmin]::FgTitle() )"
    [System.Windows.Forms.SendKeys]::SendWait('nihao'); Pump 2500
    $before = Snapshot 'before-space'
    Log "after typing edit=[$before] foreground=$( [NativeHostAdmin]::FgTitle() )"
    Shot '02-candidate.png'
    try { $mods = (Get-Process -Id $hostProc.Id).Modules | Where-Object { $_.ModuleName -match 'weasel|rime' } | ForEach-Object { $_.FileName + ' (' + $_.ModuleMemorySize + ')' }; Log ("modules=" + ($mods -join ' | ')) } catch { Log "modules err: $($_.Exception.Message)" }
    if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-before-space:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 8 | ForEach-Object { Log "  $_" } } else { Log 'panel.log MISSING' }
    [System.Windows.Forms.SendKeys]::SendWait(' '); Pump 1600
    $after = Snapshot 'after-space'
    Log "after space edit=[$after] foreground=$( [NativeHostAdmin]::FgTitle() )"
    Shot '03-after-space.png'
    if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-final:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 12 | ForEach-Object { Log "  $_" } }
    [NativeHostAdmin]::PostMessage($script:hostMain, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Pump 600
    if (-not $hostProc.HasExited) { $hostProc.Kill() }
} catch { Log "ERROR: $($_.Exception.Message)"; if ($_.ScriptStackTrace) { Log $_.ScriptStackTrace } }
$log | Set-Content -LiteralPath (Join-Path $outDir 'typing-log.txt') -Encoding UTF8
$log
