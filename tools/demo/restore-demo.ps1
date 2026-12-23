# Puts the demo database back to its prepared state. Stop the demo first. Everything done in it since the backup is lost.
param([string]$Database = "GatherFinalDemo", [string]$Name = "GatherFinalDemo-ready-2")
$ErrorActionPreference = "Stop"
if ($Database -notlike "*Demo*") { throw "This script only restores a demo database." }

$folder = (sqlcmd -S localhost -E -C -b -h -1 -W -Q "SET NOCOUNT ON; SELECT CONVERT(nvarchar(400), SERVERPROPERTY('InstanceDefaultBackupPath'))").Trim()
$file = "$folder\$Name.bak"
sqlcmd -S localhost -E -C -b -Q "RESTORE VERIFYONLY FROM DISK = N'$file' WITH CHECKSUM"
if ($LASTEXITCODE -ne 0) { throw "The backup cannot be read. Nothing was changed." }
sqlcmd -S localhost -E -C -b -Q "ALTER DATABASE [$Database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [$Database] FROM DISK = N'$file' WITH REPLACE; ALTER DATABASE [$Database] SET MULTI_USER;"
if ($LASTEXITCODE -ne 0) { throw "The restore failed. Run it again before starting the demo." }
Write-Host "$Database is back to the prepared state. Start it with start-demo.ps1."
