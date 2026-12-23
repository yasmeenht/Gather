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
- Email limits: on by default with the approved numbers ([configuration.md](configuration.md#email)).
- Jitsi calls and the weekly digest: switched off until a protected host and real email exist ([configuration.md](configuration.md)).
- Batch 10 used a different, throw-away database (`GatherBatch10Test`) for automated browser tests; that run
  does not count as this fresh-install check.

## Latest result: 23 Dec 2026 (automated, final code)

Database `GatherFinalFresh3`, code with Codex's `0a07420`, created from nothing, AI off, empty `App_Data`.

| Step | Result |
|---|---|
| `dotnet ef database update` | 12 migrations, 8 cities, no users or rooms |
| `--import-demo-providers` | 26 partners and 14 places |
| Register, code by email file, wrong and right password | passed |
| Restaurant, activity and trip: create → invite → preferences → top 3 → vote → lock → calendar → notification | passed |
| Home, New to town and partner pages, signed out | passed |

All three plans were completed. The first activity plan found no session, because its date was after the imported ones; with a nearer date it passed.
An earlier run found that the import had lost its data file (B37). That file is now `Data/Seeding/Fixtures/providers.json`, outside the public folder.

Good to know:

- The imported activity sessions are within the next 20 days. Choose dates in that time for an activity room.
- No guide has chosen places yet, so a trip has no guide to ask until a guide adds one in the partner page.
- The import needs `App:PublicOrigin`, the web folder and the fixture file. `dotnet run` finds them; a published copy started from another folder needs `--webroot` and `--contentRoot`.

An earlier run on 22 Dec (Batch 17, `GatherBatch17Fresh`) passed all 51 checks.

## Earlier result: 22 Dec 2026 (automated, Batch 13)

Run on a separate SQL Server database, `GatherBatch13FreshEf`, created from nothing by the README
command. The development database, Rooms 20–22 and their saved recommendations were not touched.

| Step | Result |
|---|---|
| `dotnet tool restore`, then `dotnet ef database update --configuration Release --connection ...` | Database created; 8 migrations, 8 cities, no users or rooms |
| App start (Development, empty `App_Data`) | First admin created from `AdminSeed:*` (one admin role) |
| `--import-demo-providers` | 40 entries read: 14 places and 26 partners added |
| Register and verify (code from `App_Data/mail`), wrong password, log out | 14/14 checks passed |
| Create → invite → preferences → top 3 → secret vote → lock → share and calendar | 66/70 checks passed |

The 4 failed checks are outdated test expectations, not product faults. The same 4 fail on the old test database:
- The city list now starts with a "Choose a city" placeholder.
- The rooms page shows member avatars instead of a "4 joined" count.
- Completing a plan before its day is correctly refused ("You can complete it after the day").
- The console errors are the 400/403/404/409 answers that the access checks provoke on purpose.

Found on the way: the import command needs the web root. `dotnet run --project MasterpieceMVC` finds it
by itself; a published copy started from another folder must be given `--webroot`.

This is an automated check. It is not Yasmeen's own manual walk-through, which is still listed in
step 5 above.
