$ErrorActionPreference = 'Continue'
$os = Get-CimInstance Win32_OperatingSystem
$cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$net = Get-NetIPConfiguration -ErrorAction SilentlyContinue | Where-Object { $_.IPv4Address } | Select-Object InterfaceAlias,@{n='IPv4';e={$_.IPv4Address.IPAddress}},@{n='Gateway';e={$_.IPv4DefaultGateway.NextHop}}
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$git = Get-Command git -ErrorAction SilentlyContinue
$curl = Get-Command curl.exe -ErrorAction SilentlyContinue
$netOk = 'not-tried'
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $r = Invoke-WebRequest -Uri 'https://builds.dotnet.microsoft.com/dotnet/scripts/v1/dotnet-install.ps1' -Method Head -TimeoutSec 25 -UseBasicParsing
    $netOk = "HTTP $($r.StatusCode)"
} catch { $netOk = "ERR: $($_.Exception.Message)" }
[pscustomobject]@{
    ComputerName = $env:COMPUTERNAME
    User = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    IsAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    OS = $os.Caption
    Build = "$($cv.CurrentBuild).$($cv.UBR)"
    Timezone = [TimeZoneInfo]::Local.Id
    FreeDiscGB = [math]::Round((Get-PSDrive C).Free / 1GB, 2)
    RamGB = [math]::Round($os.TotalVisibleMemorySize / 1MB, 2)
    Network = @($net | ForEach-Object { "$($_.InterfaceAlias) $($_.IPv4) gw=$($_.Gateway)" })
    Dotnet = if ($dotnet) { "$($dotnet.Source) $(& dotnet --version 2>&1)" } else { '(not installed)' }
    Git = if ($git) { $git.Source } else { '(not installed)' }
    Curl = if ($curl) { $curl.Source } else { '(not installed)' }
    DownloadsNet = $netOk
    Temp = $env:TEMP
    PowerShell = $PSVersionTable.PSVersion.ToString()
}
