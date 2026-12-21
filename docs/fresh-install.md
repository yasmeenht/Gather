# Fresh install check (C16)

Use this to prove the setup steps in the README on an **empty, separate database**.
It never touches the everyday development database (`Gather`), its rooms or its saved recommendations.

## What is prepared

`MasterpieceMVC/Properties/launchSettings.json` has a second profile, **Fresh database (GatherFresh)**:

| Setting | Value |
| --- | --- |
| Database | `GatherFresh` on `(localdb)\MSSQLLocalDB` |
| Address | `http://localhost:5226` (the normal profile stays on 5224) |
| Links in emails | `App:PublicOrigin = http://localhost:5226` |
| Emails | Development: written to `MasterpieceMVC/App_Data/mail`, never sent |

The profile's environment variables override only the connection string and the public origin.
Everything else (admin seed, Groq key) still comes from your user secrets.

## Steps

1. Stop the app in Visual Studio first if it is running.
2. Create the empty database (this only creates `GatherFresh`; the name is in the command, so check it before pressing Enter):

   ```powershell
   dotnet ef database update --project MasterpieceMVC --connection "Server=(localdb)\MSSQLLocalDB;Database=GatherFresh;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
   ```

   The migrations add the 8 cities and the preference tags.
3. Optional demo places and partners (same database, then the program exits):

   ```powershell
   $env:ConnectionStrings__Gather = "Server=(localdb)\MSSQLLocalDB;Database=GatherFresh;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
   dotnet run --project MasterpieceMVC -- --import-demo-providers
   Remove-Item Env:ConnectionStrings__Gather
   ```

4. In Visual Studio pick the **Fresh database (GatherFresh)** profile and run. The first admin is created from `AdminSeed:*`.
5. Walk the README checklist: register (the code is in `App_Data/mail`), create a Gather, invite, preferences,
   top 3, vote, lock, share and calendar. Write down anything that differs from the README.
6. Switch back to the normal **MasterpieceMVC** profile when finished. `GatherFresh` can stay; it is separate.

## Not covered here

- Real SMTP delivery (production only; needs real credentials, not part of this check).
- Zoom and the weekly digest: still required, waiting for their guides.
- Batch 10 used a different, throw-away database (`GatherBatch10Test`) for automated browser tests; that run
  does not count as this fresh-install check.
