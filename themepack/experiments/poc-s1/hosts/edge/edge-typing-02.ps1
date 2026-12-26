$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s1-host-matrix-edge-02'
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
public static class EdgeNative {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Fg() { IntPtr h = GetForegroundWindow(); return "0x" + h.ToInt64().ToString("X") + " " + ClassOf(h) + " | " + TitleOf(h); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(150); mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(80); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
    public static string[] Tops() {
        var l = new List<string>();
        EnumWindows((h, x) => { if (IsWindowVisible(h)) { string c = ClassOf(h); string t = TitleOf(h); if (c == "Chrome_WidgetWin_1" || c == "ApplicationFrameWindow" || t.Length > 0) l.Add(c + " | " + t); } return true; }, IntPtr.Zero);
        return l.ToArray();
    }
    public static IntPtr FindEdge() {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, x) => {
            string c = ClassOf(h); string t = TitleOf(h);
            if (c == "Chrome_WidgetWin_1" && (t.Contains("ThemePack S1 Edge Host") || t.Contains("Microsoft Edge"))) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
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
    Get-Process OneDrive,msedge -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1200
    $html = @'
<!doctype html><html><head><meta charset="utf-8"><title>ThemePack S1 Edge Host</title>
<style>body{margin:28px;font-family:"Segoe UI","Microsoft YaHei UI",sans-serif;background:#f4f7ff;color:#1b2332}textarea{width:900px;height:240px;font-size:22px;padding:12px}</style></head>
<body><h1>ThemePack S1 Edge Host</h1><p>Focus the textarea and type with the custom candidate UI.</p><textarea id="t" autofocus></textarea><script>document.getElementById('t').focus()</script></body></html>
'@
    Set-Content -LiteralPath 'C:\ThemePack\edge-host.html' -Value $html -Encoding UTF8
    Start-Process -FilePath 'msedge.exe' -ArgumentList @('--no-first-run','--no-default-browser-check','--disable-features=msEdgeFirstRunExperience','--new-window','file:///C:/ThemePack/edge-host.html') | Out-Null
    $hwnd = [IntPtr]::Zero; $deadline = (Get-Date).AddSeconds(20)
    while ((Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500; $hwnd = [EdgeNative]::FindEdge(); if ($hwnd -ne [IntPtr]::Zero) { break } }
    Log "edge hwnd=0x$($hwnd.ToInt64().ToString('X'))"
    foreach ($w in [EdgeNative]::Tops()) { if ($w -match 'Edge|Edge Host|Chrome') { Log "top: $w" } }
    if ($hwnd -ne [IntPtr]::Zero) {
        [EdgeNative]::ShowWindow($hwnd, 9) | Out-Null; [EdgeNative]::SetForegroundWindow($hwnd) | Out-Null
        Start-Sleep -Milliseconds 2500
        Shot '01-edge.png'
        [EdgeNative]::Click(420, 230); Start-Sleep -Milliseconds 800
        Log "after focus fg=$([EdgeNative]::Fg())"
        [System.Windows.Forms.SendKeys]::SendWait('nihao'); Start-Sleep -Milliseconds 3000
        Log "after typing fg=$([EdgeNative]::Fg())"
        Shot '02-candidate.png'
        try {
            $mods = @()
            foreach ($p in (Get-Process msedge -ErrorAction SilentlyContinue)) {
                try { $mods += (Get-Process -Id $p.Id).Modules | Where-Object { $_.ModuleName -match 'weasel|rime|custom-ui' } | ForEach-Object { "msedge[$($p.Id)]:" + $_.FileName + ' (' + $_.ModuleMemorySize + ')' } } catch {}
            }
            Log ("modules=" + ($mods -join ' | '))
        } catch { Log "modules err: $($_.Exception.Message)" }
        if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-before-space:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 8 | ForEach-Object { Log "  $_" } } else { Log 'panel.log MISSING before space' }
        [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep -Milliseconds 1800
        Log "after space fg=$([EdgeNative]::Fg())"
        Shot '03-after-space.png'
        [System.Windows.Forms.SendKeys]::SendWait('^a'); Start-Sleep -Milliseconds 300; [System.Windows.Forms.SendKeys]::SendWait('^c'); Start-Sleep -Milliseconds 600
        try { $clip = Get-Clipboard -Raw -ErrorAction Stop } catch { $clip = "clipboard-error:$($_.Exception.Message)" }
        Log "clipboard=[$clip]"
        if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-final:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 12 | ForEach-Object { Log "  $_" } } else { Log 'panel.log MISSING final' }
    }
} catch { Log "ERROR: $($_.Exception.Message)"; Log $_.ScriptStackTrace }
Get-Process msedge -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$log | Set-Content -LiteralPath (Join-Path $outDir 'typing-log.txt') -Encoding UTF8
$log
