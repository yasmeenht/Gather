# Saves the demo database as the "ready" state that restore-demo.ps1 brings back. Stop the demo first.
# An existing backup with the same name is not replaced: give another -Name.
param([string]$Database = "GatherFinalDemo", [string]$Name = "GatherFinalDemo-ready-2")
$ErrorActionPreference = "Stop"
if ($Database -notlike "*Demo*") { throw "This script only saves a demo database." }

$folder = (sqlcmd -S localhost -E -C -b -h -1 -W -Q "SET NOCOUNT ON; SELECT CONVERT(nvarchar(400), SERVERPROPERTY('InstanceDefaultBackupPath'))").Trim()
$file = "$folder\$Name.bak"
sqlcmd -S localhost -E -C -b -Q "DECLARE @there int; EXEC master.dbo.xp_fileexist N'$file', @there OUTPUT; IF @there = 1 THROW 50001, 'This backup exists already. Choose another -Name.', 1; BACKUP DATABASE [$Database] TO DISK = N'$file' WITH CHECKSUM; RESTORE VERIFYONLY FROM DISK = N'$file' WITH CHECKSUM;"
if ($LASTEXITCODE -ne 0) { throw "The backup was not made." }
Write-Host "Saved and checked: $file"
