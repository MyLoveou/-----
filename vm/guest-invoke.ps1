param(
  [Parameter(Mandatory)][string]$CommandFile,
  [string]$OutFile = (Join-Path $PSScriptRoot 'guest-last-output.txt'),
  [string]$VMName = 'ThemePack-Win11-26H2'
)
$ErrorActionPreference = 'Stop'
Import-Module Hyper-V
$enc = Get-Content 'D:\VMs\ThemePackLab\labadmin.credential' -Raw
$sec = ConvertTo-SecureString -String $enc.Trim()
$cred = New-Object System.Management.Automation.PSCredential('labadmin', $sec)
$body = Get-Content -LiteralPath $CommandFile -Raw -Encoding UTF8
$sb = [scriptblock]::Create($body)
$result = Invoke-Command -VMName $VMName -Credential $cred -ScriptBlock $sb -ErrorAction Stop
$result | Out-String -Width 500 | Set-Content -Path $OutFile -Encoding UTF8
$result | Format-List | Out-String -Width 500 | Write-Output
