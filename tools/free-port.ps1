# Visual Studio runs this before it builds (see MasterpieceMVC.csproj), so F5 never meets a locked file or a used port.
# It stops only a copy of Gather that was started from this same folder. Any other program is named and left alone.
param([Parameter(Mandatory)][string]$Program, [int]$Port = 5330)
$ErrorActionPreference = "Stop"
$Program = [IO.Path]::GetFullPath($Program)

Get-Process MasterpieceMVC -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Program } | ForEach-Object {
    Write-Host "Stopping the copy of Gather that was already running from this folder."
    Stop-Process -Id $_.Id -ErrorAction SilentlyContinue
    $null = $_.WaitForExit(10000)
}

$used = Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue | Select-Object -First 1
if ($used) {
    $other = Get-Process -Id $used.OwningProcess -ErrorAction SilentlyContinue
    Write-Host "error GATHER1: Port $Port is used by $($other.ProcessName) (process $($used.OwningProcess), $($other.Path)). Close it and press F5 again."
    exit 1
}
