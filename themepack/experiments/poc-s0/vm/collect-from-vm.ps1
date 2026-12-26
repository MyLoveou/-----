param(
    [string]$VMName = 'ThemePack-Win11-26H2',
    [string]$GuestRoot = 'C:\ThemePack\evidence',
    [string]$GuestRun = 'vm-01',
    [Parameter(Mandatory)][string]$LocalPath,
    [string]$OutFile = ''
)
$ErrorActionPreference = 'Stop'
Import-Module Hyper-V
$log = New-Object System.Collections.Generic.List[string]
try {
    $enc = Get-Content -LiteralPath 'D:\VMs\ThemePackLab\labadmin.credential' -Raw
    $sec = ConvertTo-SecureString -String $enc.Trim()
    $cred = New-Object System.Management.Automation.PSCredential('labadmin', $sec)
    $session = New-PSSession -VMName $VMName -Credential $cred -ErrorAction Stop
    try {
        $guestRunPath = Join-Path $GuestRoot $GuestRun
        $check = Invoke-Command -Session $session -ScriptBlock { param($p) Test-Path -LiteralPath $p } -ArgumentList $guestRunPath
        if (-not $check) { throw "guest evidence path missing: $guestRunPath" }
        New-Item -ItemType Directory -Force -Path $LocalPath | Out-Null
        Copy-Item -FromSession $session -Path (Join-Path $guestRunPath '*') -Destination $LocalPath -Recurse -Force
        $console = Join-Path $GuestRoot 'vm-run-console.txt'
        if (Invoke-Command -Session $session -ScriptBlock { param($p) Test-Path -LiteralPath $p } -ArgumentList $console) {
            Copy-Item -FromSession $session -LiteralPath $console -Destination (Join-Path $LocalPath 'vm-run-console.txt') -Force
        }
        $count = (Get-ChildItem -LiteralPath $LocalPath -Recurse -File | Measure-Object).Count
        $log.Add("COLLECT_OK files=$count local=$LocalPath")
    } finally {
        if ($session) { Remove-PSSession $session -ErrorAction SilentlyContinue }
    }
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
} catch {
    $log.Add("COLLECT_FAILED: $($_.Exception.Message)")
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
    exit 1
}
