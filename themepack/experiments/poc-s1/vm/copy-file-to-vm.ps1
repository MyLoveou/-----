param(
    [string]$VMName = 'ThemePack-Win11-26H2',
    [Parameter(Mandatory)][string]$LocalPath,
    [Parameter(Mandatory)][string]$GuestPath
)
$ErrorActionPreference = 'Stop'
Import-Module Hyper-V
$enc = Get-Content -LiteralPath 'D:\VMs\ThemePackLab\labadmin.credential' -Raw
$sec = ConvertTo-SecureString -String $enc.Trim()
$cred = New-Object System.Management.Automation.PSCredential('labadmin', $sec)
$session = New-PSSession -VMName $VMName -Credential $cred -ErrorAction Stop
try {
    $parent = Split-Path -Parent $GuestPath
    Invoke-Command -Session $session -ScriptBlock { param($d) New-Item -ItemType Directory -Force -Path $d | Out-Null } -ArgumentList $parent | Out-Null
    Copy-Item -ToSession $session -LiteralPath $LocalPath -Destination $GuestPath -Force
    $info = Invoke-Command -Session $session -ScriptBlock { param($p) (Get-Item -LiteralPath $p).Length } -ArgumentList $GuestPath
    Write-Output "COPIED $GuestPath ($info bytes)"
} finally {
    if ($session) { Remove-PSSession $session -ErrorAction SilentlyContinue }
}
