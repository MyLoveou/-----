$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s1-host-matrix-startsearch-01'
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
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class StartNative {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Fg() { IntPtr h = GetForegroundWindow(); return "0x" + h.ToInt64().ToString("X") + " " + ClassOf(h) + " | " + TitleOf(h); }
    public static string[] Tops() {
        var l = new List<string>();
        EnumWindows((h, x) => { if (IsWindowVisible(h)) { string c = ClassOf(h); string t = TitleOf(h); if (t.Length > 0 || c == "Windows.UI.Core.CoreWindow" || c == "Windows.UI.Composition.DesktopWindowContentBridge") l.Add(c + " | " + t); } return true; }, IntPtr.Zero);
        return l.ToArray();
    }
    public static void Tap(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(60); keybd_event(vk, 0, 2, UIntPtr.Zero); }
}
"@
function Shot([string]$name) {
    try {
        $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
        $bmp.Save((Join-Path $outDir $name), [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose(); Log "shot $name"
    } catch { Log "shot $name ERROR $($_.Exception.Message)" }
}
try {
    Log "session=$((Get-Process -Id $PID).SessionId)"
    Get-Process OneDrive,SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1000
    [StartNative]::Tap(0x5B); Start-Sleep -Milliseconds 1400
    Log "after win-key fg=$([StartNative]::Fg())"
    Shot '01-start.png'
    [System.Windows.Forms.SendKeys]::SendWait('nihao'); Start-Sleep -Milliseconds 3200
    Log "after typing fg=$([StartNative]::Fg())"
    Shot '02-candidate.png'
    try {
        $mods = @()
        foreach ($name in @('SearchHost','StartMenuExperienceHost','TextInputHost')) {
            foreach ($p in (Get-Process $name -ErrorAction SilentlyContinue)) {
                try { $mods += (Get-Process -Id $p.Id).Modules | Where-Object { $_.ModuleName -match 'weasel|rime|custom-ui' } | ForEach-Object { "$name[$($p.Id)]:" + $_.FileName + ' (' + $_.ModuleMemorySize + ')' } } catch {}
            }
        }
        Log ("modules=" + ($mods -join ' | '))
    } catch { Log "modules err: $($_.Exception.Message)" }
    foreach ($w in [StartNative]::Tops()) { if ($w -match 'Search|Start|Windows 输入|CoreWindow') { Log "top: $w" } }
    if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-before-space:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 8 | ForEach-Object { Log "  $_" } } else { Log 'panel.log MISSING before space' }
    [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep -Milliseconds 1800
    Log "after space fg=$([StartNative]::Fg())"
    Shot '03-after-space.png'
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 600; [StartNative]::Tap(0x5B); Start-Sleep -Milliseconds 800
    Shot '04-after-esc.png'
    if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-final:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 12 | ForEach-Object { Log "  $_" } } else { Log 'panel.log MISSING final' }
} catch { Log "ERROR: $($_.Exception.Message)"; Log $_.ScriptStackTrace }
$log | Set-Content -LiteralPath (Join-Path $outDir 'typing-log.txt') -Encoding UTF8
$log
