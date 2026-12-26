param(
    [string]$VMName = 'ThemePack-Win11-26H2',
    [Parameter(Mandatory)][string]$ZipPath,
    [string]$GuestRoot = 'C:\ThemePack',
    [string]$OutFile = ''
)
$ErrorActionPreference = 'Stop'
Import-Module Hyper-V
$log = New-Object System.Collections.Generic.List[string]
try {
    $credPath = 'D:\VMs\ThemePackLab\labadmin.credential'
    $enc = Get-Content -LiteralPath $credPath -Raw
    $sec = ConvertTo-SecureString -String $enc.Trim()
    $cred = New-Object System.Management.Automation.PSCredential('labadmin', $sec)
    $session = New-PSSession -VMName $VMName -Credential $cred -ErrorAction Stop
    try {
        $setup = Invoke-Command -Session $session -ScriptBlock {
            param($r)
            New-Item -ItemType Directory -Force -Path $r | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $r 'evidence') | Out-Null
            New-Item -ItemType Directory -Force -Path (Join-Path $r 'scripts') | Out-Null
            $PSVersionTable.PSVersion.ToString()
        } -ArgumentList $GuestRoot
        $log.Add("guest setup ok: $setup")
        $guestZip = Join-Path $GuestRoot 'themepack.zip'
        Copy-Item -ToSession $session -LiteralPath $ZipPath -Destination $guestZip -Force
        $log.Add("copied zip: $((Get-Item -LiteralPath $ZipPath).Length) bytes")
        $extract = Invoke-Command -Session $session -ScriptBlock {
            param($r, $z)
            $dest = Join-Path $r 'themepack'
            # Preserve .tools\dotnet (installed SDK) and overwrite source in place; earlier build servers may hold dotnet DLLs.
            Get-Process dotnet -ErrorAction SilentlyContinue | Where-Object { $_.Path -like (Join-Path $dest '.tools*') } | Stop-Process -Force -ErrorAction SilentlyContinue
            Expand-Archive -LiteralPath $z -DestinationPath $r -Force
            Remove-Item -LiteralPath $z -Force
            "extracted: " + (Test-Path -LiteralPath (Join-Path $dest 'global.json')) + "; sdk: " + (Test-Path -LiteralPath (Join-Path $dest '.tools\dotnet\dotnet.exe'))
        } -ArgumentList $GuestRoot, $guestZip
        $log.Add($extract)
    } finally {
        if ($session) { Remove-PSSession $session -ErrorAction SilentlyContinue }
    }
    $log.Add('STAGE_OK')
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
} catch {
    $log.Add("STAGE_FAILED: $($_.Exception.Message)")
    $log | ForEach-Object { Write-Output $_ }
    if ($OutFile) { $log | Set-Content -LiteralPath $OutFile -Encoding UTF8 }
    exit 1
}
