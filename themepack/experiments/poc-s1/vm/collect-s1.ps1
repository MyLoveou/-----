param(
    [string]$VMName = 'ThemePack-Win11-26H2',
    [string]$GuestPath = 'C:\ThemePack\evidence\s1-preview-vm-01',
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
        $exists = Invoke-Command -Session $session -ScriptBlock { param($p) Test-Path -LiteralPath $p } -ArgumentList $GuestPath
        if (-not $exists) { throw "guest evidence path missing: $GuestPath" }
        New-Item -ItemType Directory -Force -Path $LocalPath | Out-Null
        Copy-Item -FromSession $session -Path (Join-Path $GuestPath '*') -Destination $LocalPath -Recurse -Force
        $count = (Get-ChildItem -LiteralPath $LocalPath -Recurse -File | Measure-Object).Count
        $log.Add("COLLECT_S1_OK files=$count local=$LocalPath")
    } finally {
        if ($session) { Remove-PSSession $session -ErrorAction SilentlyContinue }
    }
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
} catch {
    $log.Add("COLLECT_S1_FAILED: $($_.Exception.Message)")
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
    exit 1
}
