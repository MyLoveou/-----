$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s1-host-matrix-notepad-admin-01'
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
public static class NotepadNative {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static string FgTitle() { var b = new StringBuilder(512); GetWindowTextW(GetForegroundWindow(), b, 512); return b.ToString(); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(180); mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(100); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
    public static string[] Windows() {
        var list = new List<string>();
        EnumWindows((h, l) => {
            if (!IsWindowVisible(h)) return true;
            var t = new StringBuilder(512); GetWindowText(h, t, 512);
            var c = new StringBuilder(256); GetClassName(h, c, 256);
            uint pid; GetWindowThreadProcessId(h, out pid);
            string title = t.ToString();
            if (title.Length > 0 || c.ToString().Contains("Notepad")) list.Add("hwnd=" + h.ToInt64() + "|pid=" + pid + "|class=" + c + "|title=" + title);
            return true;
        }, IntPtr.Zero);
        return list.ToArray();
    }
}
"@
[NotepadNative]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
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
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $isAdmin = (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    $groups = (& whoami.exe /groups 2>&1) -join ' '
    Log "session=$((Get-Process -Id $PID).SessionId) user=$($id.Name) admin=$isAdmin highIntegrity=$($groups -match 'S-1-16-12288')"
    Get-Process Notepad,WindowsNotepad -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    $before = [NotepadNative]::Windows()

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class TokenProbe {
    [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool OpenProcessToken(IntPtr h, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool GetTokenInformation(IntPtr token, int cls, out uint info, uint len, out uint ret);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    public static string Elev(int pid) {
        IntPtr hp = OpenProcess(0x1000, false, pid);
        if (hp == IntPtr.Zero) return "openfail:" + Marshal.GetLastWin32Error();
        IntPtr tok; if (!OpenProcessToken(hp, 0x0008, out tok)) { CloseHandle(hp); return "tokenfail:" + Marshal.GetLastWin32Error(); }
        uint elev = 0, ret = 0; bool ok = GetTokenInformation(tok, 20, out elev, 4, out ret);
        CloseHandle(tok); CloseHandle(hp);
        return ok ? (elev != 0 ? "elevated" : "not-elevated") : "infofail:" + Marshal.GetLastWin32Error();
    }
}
"@
    try { Start-Process notepad.exe -Verb RunAs | Out-Null; Log 'launched notepad.exe -Verb RunAs' } catch { Log "runas launch error: $($_.Exception.Message)"; Start-Process notepad.exe | Out-Null; Log 'launched notepad.exe plain' }
    Pump 3500
    $wins = [NotepadNative]::Windows()
    Log '--- notepad processes (token elevation probe):'
    $np = Get-Process | Where-Object { $_.ProcessName -match 'Notepad' }
    foreach ($p in $np) { Log "  notepad pid=$($p.Id) name=$($p.ProcessName) session=$($p.SessionId) elevation=$([TokenProbe]::Elev($p.Id)) path=$($p.Path)" }
    Log '--- windows after launching notepad:'
    foreach ($w in $wins) { Log "  $w" }
    $cand = $null
    foreach ($w in $wins) {
        if ($w -match 'Notepad|记事本' -and $w -notmatch 'ApplicationFrameHost') { $cand = $w; break }
    }
    if (-not $cand) { foreach ($w in $wins) { if ($w -match 'Notepad|记事本') { $cand = $w; break } } }
    if (-not $cand) { Log 'NO NOTEPAD WINDOW FOUND'; throw 'notepad window not found' }
    Log "chosen window: $cand"
    $hwndStr = ($cand -split '\|')[0] -replace 'hwnd=', ''
    $hwnd = [IntPtr][int64]$hwndStr
    [NotepadNative]::ShowWindow($hwnd, 9) | Out-Null
    [NotepadNative]::SetForegroundWindow($hwnd) | Out-Null
    Pump 500
    [NotepadNative]::Click(600, 420); Pump 700
    Log "after focus foreground=$( [NotepadNative]::FgTitle() )"
    [System.Windows.Forms.SendKeys]::SendWait('nihao'); Pump 2600
    Log "after typing foreground=$( [NotepadNative]::FgTitle() )"
    Shot '02-candidate.png'
    try { $mods = @(); foreach ($p in (Get-Process | Where-Object { $_.ProcessName -match 'Notepad' })) { try { $mods += (Get-Process -Id $p.Id).Modules | Where-Object { $_.ModuleName -match 'weasel|rime' } | ForEach-Object { "$($p.ProcessName)[$($p.Id)]:" + $_.FileName + ' (' + $_.ModuleMemorySize + ')' } } catch {} }; Log ("modules=" + ($mods -join ' | ')) } catch { Log "modules err: $($_.Exception.Message)" }
    if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-before-space:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 8 | ForEach-Object { Log "  $_" } } else { Log 'panel.log MISSING' }
    [System.Windows.Forms.SendKeys]::SendWait(' '); Pump 1600
    Shot '03-after-space.png'
    [System.Windows.Forms.SendKeys]::SendWait('^a'); Pump 300
    [System.Windows.Forms.SendKeys]::SendWait('^c'); Pump 600
    $clip = ''
    try { $clip = (Get-Clipboard -Raw -ErrorAction Stop) } catch { $clip = "clipboard-error:$($_.Exception.Message)" }
    Log "clipboard=[$clip] foreground=$( [NotepadNative]::FgTitle() )"
    if (Test-Path -LiteralPath $env:THEMEPACK_S1_UI_LOG) { Log 'panel.log-tail-final:'; Get-Content -LiteralPath $env:THEMEPACK_S1_UI_LOG -Tail 12 | ForEach-Object { Log "  $_" } }
    Get-Process Notepad,WindowsNotepad -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
} catch { Log "ERROR: $($_.Exception.Message)"; if ($_.ScriptStackTrace) { Log $_.ScriptStackTrace } }
$log | Set-Content -LiteralPath (Join-Path $outDir 'typing-log.txt') -Encoding UTF8
$log
