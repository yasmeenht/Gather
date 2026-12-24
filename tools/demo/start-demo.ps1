# Starts the final demo on http://localhost:5300. Stop it with Ctrl+C.
# It uses its own published copy, its own database and its own App_Data folder, so it can run beside Visual Studio.
param([string]$DemoHome = "$HOME\GatherFinalDemo", [string]$Database = "GatherFinalDemo", [int]$Port = 5300)
$ErrorActionPreference = "Stop"
if (-not (Test-Path "$DemoHome\app\MasterpieceMVC.dll")) { throw "Publish the app first: dotnet publish MasterpieceMVC -c Release -o `"$DemoHome\app`"" }

# Visitors share one network at a presentation, so this machine accepts more sign-ups per hour than the approved 12.
dotnet "$DemoHome\app\MasterpieceMVC.dll" --urls "http://localhost:$Port" --environment Development `
  --contentRoot "$DemoHome\root" --webroot "$DemoHome\app\wwwroot" `
  "--ConnectionStrings:Gather=Server=localhost;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True" `
  "--App:PublicOrigin=http://localhost:$Port" "--MailQuota:Verification:Ip=60"
