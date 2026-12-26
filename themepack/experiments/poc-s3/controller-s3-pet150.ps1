$ErrorActionPreference = 'Continue'
$outDir = 'C:\ThemePack\evidence\s3-poc-pet-150-01'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class S3CtrlNative {
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    public static string Fg() { IntPtr h=GetForegroundWindow(); var c=new StringBuilder(256); GetClassName(h,c,256); var t=new StringBuilder(256); GetWindowText(h,t,256); return "0x"+h.ToInt64().ToString("X")+" "+c+" | "+t; }
    public static void Down() { mouse_event(2,0,0,0,UIntPtr.Zero); }
    public static void Up() { mouse_event(4,0,0,0,UIntPtr.Zero); }
}
"@
[S3CtrlNative]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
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
function ReadState { try { $p=Join-Path $outDir 'state.json'; if(Test-Path -LiteralPath $p){ return (Get-Content -LiteralPath $p -Raw -Encoding UTF8 | ConvertFrom-Json) } } catch {}; return $null }
function WaitPhase([string]$phase, [int]$timeoutMs = 8000) {
    $deadline=(Get-Date).AddMilliseconds($timeoutMs)
    while((Get-Date) -lt $deadline){ $s=ReadState; if($s -and $s.phase -eq $phase){ return $s }; Start-Sleep -Milliseconds 60 }
    return $null
}
function Cmd([string]$c) { Set-Content -LiteralPath (Join-Path $outDir 'command.txt') -Value $c -Encoding ASCII; L "cmd=$c" }
function Click([int]$x,[int]$y) { [S3CtrlNative]::SetCursorPos($x,$y) | Out-Null; Start-Sleep -Milliseconds 120; [S3CtrlNative]::Down(); Start-Sleep -Milliseconds 70; [S3CtrlNative]::Up(); Start-Sleep -Milliseconds 100 }
function Drag([int]$x1,[int]$y1,[int]$x2,[int]$y2,[string]$midShot) {
    [S3CtrlNative]::SetCursorPos($x1,$y1) | Out-Null; Start-Sleep -Milliseconds 180
    [S3CtrlNative]::Down(); Start-Sleep -Milliseconds 160
    for($i=1; $i -le 12; $i++){
        $x=[int]($x1 + ($x2-$x1)*$i/12); $y=[int]($y1 + ($y2-$y1)*$i/12)
        [S3CtrlNative]::SetCursorPos($x,$y) | Out-Null; Start-Sleep -Milliseconds 55
        if($i -eq 6 -and $midShot){ Shot $midShot }
    }
    Start-Sleep -Milliseconds 180; [S3CtrlNative]::Up(); Start-Sleep -Milliseconds 200
}
function Snap([string]$tag) {
    $s=ReadState
    if($s){ L "$tag phase=$($s.phase) edit=$($s.editMode) dip=$($s.widgetDip -join ',') rectPx=$($s.widgetRectPx -join ',') handlePx=$(if($s.handleRectPx){$s.handleRectPx -join ','}else{'none'}) rev=$($s.profileRevision) epoch=$($s.activeEpoch) targetClicks=$($s.targetClicks) petClicks=$($s.petClicks) fg=$([S3CtrlNative]::Fg())" }
    else { L "$tag state unavailable" }
}
try {
    Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'OneDrive' -ErrorAction SilentlyContinue
    Get-Process OneDrive,SystemSettings,ThemePack.S3PoC -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1200
    foreach($n in @('state.json','command.txt','s3-log.txt','target-log.txt','profile.json','active.json')){ $p=Join-Path $outDir $n; if(Test-Path -LiteralPath $p){ Remove-Item -LiteralPath $p -Force } }
    $exe='C:\ThemePack\s3\ThemePack.S3PoC.exe'
    $p = Start-Process -FilePath $exe -ArgumentList @('--state-dir',$outDir) -WorkingDirectory 'C:\ThemePack\s3' -PassThru
    L "app started pid=$($p.Id) initial-fg=$([S3CtrlNative]::Fg())"
    $s = $null; $deadline=(Get-Date).AddSeconds(45)
    while((Get-Date) -lt $deadline){ $s=ReadState; if($s -and $s.phase -eq 'ready'){ break }; Start-Sleep -Milliseconds 100 }
    if(-not $s -or $s.phase -ne 'ready'){ throw 'app did not reach ready' }
    Start-Sleep -Milliseconds 500
    Get-Process OneDrive -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 800
    Snap 'ready'; L "ready-fg=$([S3CtrlNative]::Fg())"; Shot '01-normal.png'
    $po=$s.petOpaquePx; $pt=$s.petTransparentPx
    L "pet test: rect=$($s.petRectPx -join ',') opaquePx=$($po -join ',') transparentPx=$($pt -join ',') petClicks=$($s.petClicks) targetClicks=$($s.targetClicks)"
    Click $po[0] $po[1]; Start-Sleep -Milliseconds 700
    $s=ReadState; L "pet-opaque: petClicks=$($s.petClicks) targetClicks=$($s.targetClicks) fg=$([S3CtrlNative]::Fg())"; Shot '01b-pet-opaque.png'
    Click $pt[0] $pt[1]; Start-Sleep -Milliseconds 700
    $s=ReadState; L "pet-transparent: petClicks=$($s.petClicks) targetClicks=$($s.targetClicks) fg=$([S3CtrlNative]::Fg())"; Shot '01c-pet-transparent.png'

    # 1. normal state: click inside widget must pass through to the target behind.
    $r=$s.widgetRectPx; $cx=[int](($r[0]+$r[2])/2); $cy=[int](($r[1]+$r[3])/2)
    L "normal click-through at widget center=($cx,$cy) targetClicksBefore=$($s.targetClicks)"
    Get-Process OneDrive -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 300
    Click $cx $cy; Start-Sleep -Milliseconds 700
    Snap 'after-clickthrough'; Shot '02-after-clickthrough.png'
    if(Test-Path (Join-Path $outDir 'target-log.txt')){ L "target-log: $((Get-Content (Join-Path $outDir 'target-log.txt') -Raw).Trim())" }

    # 2. layout.begin -> drag handle -> preview (in memory) -> commit.
    Get-Process OneDrive -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 300
    Cmd 'begin'; $s=WaitPhase 'editing' 5000
    if(-not $s){ throw 'begin did not enter editing' }
    Start-Sleep -Milliseconds 500; Snap 'editing'; Shot '03-edit.png'
    $h=$s.handleRectPx; $hx=[int](($h[0]+$h[2])/2); $hy=[int](($h[1]+$h[3])/2)
    L "drag handle from ($hx,$hy) by (-180,+90)"
    $revBefore=$s.profileRevision; $epochBefore=$s.activeEpoch; $clicksBefore=$s.targetClicks
    Drag $hx $hy ($hx-180) ($hy+90) '04-dragging.png'
    $s=WaitPhase 'previewed' 4000
    if(-not $s){ throw 'drag did not reach previewed' }
    Snap 'previewed'; Shot '05-previewed.png'
    L "preview-inmemory revBefore=$revBefore revNow=$($s.profileRevision) epochBefore=$epochBefore epochNow=$($s.activeEpoch) clicksBefore=$clicksBefore clicksNow=$($s.targetClicks)"
    $prof=Get-Content (Join-Path $outDir 'profile.json') -Raw -Encoding UTF8 | ConvertFrom-Json; L "profile-during-preview revision=$($prof.revision) offset=$($prof.options.'widgets.s3.geometry'.offset.x),$($prof.options.'widgets.s3.geometry'.offset.y)"

    Cmd 'commit'; $s=WaitPhase 'committed' 5000
    if(-not $s){ throw 'commit did not reach committed' }
    Start-Sleep -Milliseconds 500; Snap 'committed'; Shot '06-committed.png'
    $prof=Get-Content (Join-Path $outDir 'profile.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $act=Get-Content (Join-Path $outDir 'active.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    L "after-commit profile.revision=$($prof.revision) offset=$($prof.options.'widgets.s3.geometry'.offset.x),$($prof.options.'widgets.s3.geometry'.offset.y) active.epoch=$($act.epoch) geometryOffset=$($act.geometry.offset.x),$($act.geometry.offset.y)"

    # 3. click-through restored after commit.
    $r=$s.widgetRectPx; $cx=[int](($r[0]+$r[2])/2); $cy=[int](($r[1]+$r[3])/2)
    $clicksBefore=$s.targetClicks
    L "post-commit click-through at new center=($cx,$cy) targetClicksBefore=$clicksBefore"
    Click $cx $cy; Start-Sleep -Milliseconds 700
    Snap 'after-commit-clickthrough'; Shot '07-after-commit-clickthrough.png'

    # 4. begin -> drag -> cancel (profile unchanged, widget restored).
    Cmd 'begin'; $s=WaitPhase 'editing' 5000
    if(-not $s){ throw 'second begin failed' }
    Start-Sleep -Milliseconds 400
    $h=$s.handleRectPx; $hx=[int](($h[0]+$h[2])/2); $hy=[int](($h[1]+$h[3])/2); $rectBefore=$s.widgetRectPx -join ','
    Drag $hx $hy ($hx+120) ($hy-60) $null
    $s=WaitPhase 'previewed' 4000
    if(-not $s){ throw 'second drag did not reach previewed' }
    Snap 'previewed-2'
    Cmd 'cancel'; $s=WaitPhase 'cancelled' 5000
    if(-not $s){ throw 'cancel did not reach cancelled' }
    Start-Sleep -Milliseconds 500; Snap 'cancelled'; Shot '08-cancelled.png'
    L "cancel-check rectBefore=$rectBefore rectAfter=$($s.widgetRectPx -join ',') rev=$($s.profileRevision) epoch=$($s.activeEpoch)"

    # 5. begin -> drag far past bottom-right -> clamp -> cancel.
    Cmd 'begin'; $s=WaitPhase 'editing' 5000
    if(-not $s){ throw 'third begin failed' }
    Start-Sleep -Milliseconds 400
    $h=$s.handleRectPx; $hx=[int](($h[0]+$h[2])/2); $hy=[int](($h[1]+$h[3])/2)
    Drag $hx $hy ($hx+1200) ($hy+900) $null
    $s=WaitPhase 'previewed' 4000
    if(-not $s){ throw 'clamp drag did not reach previewed' }
    Snap 'clamped-preview'; Shot '09-clamped-preview.png'
    $work=$s.workAreaPx; $r=$s.widgetRectPx
    L "clamp-check rect=$($r -join ',') workArea=$($work -join ',') within=$($r[0] -ge $work[0] -and $r[1] -ge $work[1] -and $r[2] -le $work[2] -and $r[3] -le $work[3])"
    Cmd 'cancel'; $s=WaitPhase 'cancelled' 5000; Start-Sleep -Milliseconds 400; Snap 'cancelled-2'

    Cmd 'quit'; Start-Sleep -Milliseconds 800
    if(-not $p.HasExited){ $p.WaitForExit(6000) | Out-Null }
    L "app exited=$($p.HasExited) exitCode=$(if($p.HasExited){$p.ExitCode}else{'n/a'})"
    Start-Sleep -Milliseconds 600; Shot '10-after-quit.png'
} catch { L "ERROR: $($_.Exception.Message)"; L $_.ScriptStackTrace; Shot '99-error.png' }
$log | Set-Content -LiteralPath (Join-Path $outDir 'controller-s3-log.txt') -Encoding UTF8
$log
