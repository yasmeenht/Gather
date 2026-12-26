# Starts the newest verified version of Gather on http://localhost:5330. Stop it with Ctrl+C.
# Run it from C:\Users\user\GatherRepo\latest. It has its own LocalDB instance, database and App_Data folder,
# so it never touches the submission, the demo or the older development database.
#
#   .\start-gather.ps1              update to the newest verified checkpoint, build, migrate, run
#   .\start-gather.ps1 -NoBrowser   the same, without opening the browser
#   .\start-gather.ps1 -WithAi      use the Groq key from your user secrets (off by default)
param([switch]$NoBrowser, [switch]$WithAi)
$ErrorActionPreference = "Stop"

$port = 5330
$url = "http://localhost:$port"
$instance = "GatherImprovements"
$database = "GatherLatest"
$checkpoint = "gather-verified"
$project = Join-Path $PSScriptRoot "MasterpieceMVC\MasterpieceMVC.csproj"
$program = Join-Path $PSScriptRoot "MasterpieceMVC\bin\Debug\net10.0\MasterpieceMVC.exe"
$accounts = Join-Path $PSScriptRoot "docs\test-accounts.md"
$connection = "Server=(localdb)\$instance;Database=$database;Trusted_Connection=True;TrustServerCertificate=True"

function Assert-Success([string]$Step) { if ($LASTEXITCODE -ne 0) { throw "$Step failed. The app was not started." } }

# This folder shows verified checkpoints only. Work in progress lives on a branch in another folder.
if (git -C $PSScriptRoot branch --show-current) { throw "Run this from the 'latest' folder. This folder is a working branch." }
if (git -C $PSScriptRoot status --porcelain) { throw "Files in this folder were changed. Undo or move those changes first; nothing was overwritten." }
$verified = git -C $PSScriptRoot rev-parse "$checkpoint^{commit}"
Assert-Success "Finding the verified checkpoint"
if ((git -C $PSScriptRoot rev-parse HEAD) -ne $verified) {
    git -C $PSScriptRoot checkout --quiet --detach $verified
    Assert-Success "Moving to the verified checkpoint"
    # The script itself may have changed with the checkpoint.
    & $PSCommandPath @PSBoundParameters
    return
}

# Only an earlier copy started from this same folder is stopped. Any other program on the port is left alone.
Get-Process MasterpieceMVC -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $program } | ForEach-Object {
    Write-Host "Stopping the copy that was already running."
    Stop-Process -Id $_.Id
    $_.WaitForExit()
}
if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { throw "Another program uses port $port. Close it and try again." }

$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__Gather = $connection
$env:App__PublicOrigin = $url
${env:Logging__LogLevel__Microsoft.EntityFrameworkCore} = "Warning"
$env:Ai__Enabled = if ($WithAi) { "true" } else { "false" }

Push-Location $PSScriptRoot
try {
    if ((sqllocaldb info) -notcontains $instance) { sqllocaldb create $instance | Out-Null; Assert-Success "Creating the LocalDB instance" }

    dotnet build $project --nologo --verbosity quiet
    Assert-Success "The build"
    $built = (Get-Item $program).VersionInfo.ProductVersion
    if ($built -notlike "*$verified*") { throw "The build does not match the checkpoint ($built). The app was not started." }

    dotnet tool restore --verbosity quiet
    Assert-Success "Restoring the database tool"
    dotnet ef database update --no-build --project $project --connection $connection
    Assert-Success "Updating the database"

    # Adds new example places and details. Places that are already here, or were changed by hand, stay as they are.
    & $program --contentRoot (Split-Path $project) --import-demo-providers
    Assert-Success "Importing the example places"

    # First run only: the example rooms. The example accounts are written to a file that Git ignores.
    if (-not (Test-Path $accounts)) {
        $password = "Gather-" + [guid]::NewGuid().ToString("N").Substring(0, 10) + "-A1"
        $env:Demo__Password = $password
        & $program --contentRoot (Split-Path $project) --seed-demo
        $env:Demo__Password = $null
        Assert-Success "Preparing the example rooms"
        Set-Content -Path $accounts -Encoding utf8 -Value @(
            "# Example accounts for $url (invented people, this database only)", "",
            "- gather.demo.lina@example.test (room manager)", "- gather.demo.rami@example.test (member)", "",
            "Password for both: $password", "", "The administrator uses the AdminSeed values in your user secrets.")
    }

    # The example partners use the same password, so every partner portal can be opened too.
    $saved = [regex]::Match((Get-Content $accounts -Raw), 'Gather-[0-9a-f]{10}-A1').Value
    if ($saved) {
        $env:Demo__Password = $saved
        & $program --contentRoot (Split-Path $project) --open-demo-partners
        $env:Demo__Password = $null
        Assert-Success "Opening the example partners"
        if (-not (Select-String -Path $accounts -Pattern "events1@gather.demo" -Quiet)) {
            Add-Content -Path $accounts -Encoding utf8 -Value @("", "Partners, with the same password:", "",
                "- restaurant-0@gather.demo (restaurant)", "- provider-pottery@gather.demo (activities)", "- guide1@gather.demo (tour guide)",
                "- events1@gather.demo, events3@gather.demo (event organisers in Amman)")
        }
    }

    $app = Start-Process $program -ArgumentList "--urls", $url, "--contentRoot", "`"$(Split-Path $project)`"" -NoNewWindow -PassThru
    $null = $app.Handle
    try {
        $ready = $false
        for ($i = 0; $i -lt 60 -and -not $ready -and -not $app.HasExited; $i++) {
            Start-Sleep -Milliseconds 500
            try { $ready = (Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200 } catch { }
        }
        if (-not $ready) { throw "The app did not answer on $url." }
        Write-Host ""
        Write-Host "Gather is running:  $url" -ForegroundColor Green
        Write-Host "Checkpoint:         $(git log -1 --format='%h  %cd  %s' --date=format:'%d %b %Y %H:%M')"
        Write-Host "Database:           (localdb)\$instance, $database"
        Write-Host "Example accounts:   $accounts"
        Write-Host "Stop with Ctrl+C."
        if (-not $NoBrowser) { Start-Process $url }
        $app.WaitForExit()
    }
    finally { if (-not $app.HasExited) { Stop-Process -Id $app.Id } }
}
finally { Pop-Location }
