param(
    [string]$VMName = 'ThemePack-Win11-26H2',
    [Parameter(Mandatory)][string]$ExePath,
    [Parameter(Mandatory)][string]$InputsDir,
    [Parameter(Mandatory)][string]$MatrixScript,
    [string]$GuestRoot = 'C:\ThemePack\s1-preview',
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
        Invoke-Command -Session $session -ScriptBlock {
            param($r)
            if (Test-Path -LiteralPath $r) { Remove-Item -LiteralPath $r -Recurse -Force }
            New-Item -ItemType Directory -Force -Path $r | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $r 'inputs') | Out-Null
        } -ArgumentList $GuestRoot | Out-Null
        Copy-Item -ToSession $session -LiteralPath $ExePath -Destination (Join-Path $GuestRoot 'ThemePack.InputPreview.exe') -Force
        Copy-Item -ToSession $session -LiteralPath $MatrixScript -Destination (Join-Path $GuestRoot 'run-s1-matrix.ps1') -Force
        foreach ($f in Get-ChildItem -LiteralPath $InputsDir -Filter '*.json' -File) {
            Copy-Item -ToSession $session -LiteralPath $f.FullName -Destination (Join-Path $GuestRoot 'inputs') -Force
        }
        $list = Invoke-Command -Session $session -ScriptBlock {
            param($r)
            Get-ChildItem -LiteralPath (Join-Path $r 'inputs') -File | ForEach-Object { $_.Name + ':' + $_.Length }
        } -ArgumentList $GuestRoot
        $log.Add("inputs: $($list -join ', ')")
        $log.Add("STAGE_S1_OK guest=$GuestRoot")
    } finally {
        if ($session) { Remove-PSSession $session -ErrorAction SilentlyContinue }
    }
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
} catch {
    $log.Add("STAGE_S1_FAILED: $($_.Exception.Message)")
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
    exit 1
}
