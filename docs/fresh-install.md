# Fresh install check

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

## Latest result: 26 Dec 2026

The present version was started on a new, empty database: 20 migrations, 8 cities and the example data. All four kinds of plans were completed
in a browser. Details: [final-regression.md](reports/final-regression.md).

## Earlier result: 23 Dec 2026 (the submitted version)

Database `GatherFinalFresh3`, created from nothing, AI off, empty `App_Data`.

| Step | Result |
|---|---|
| `dotnet ef database update` | 12 migrations, 8 cities, no users or rooms |
| `--import-demo-providers` | 26 partners and 14 places |
| Register, code by email file, wrong and right password | passed |
| Restaurant, activity and trip: create → invite → preferences → top 3 → vote → lock → calendar → notification | passed |
| Home, New to town and partner pages, signed out | passed |

All three plans were completed. The first activity plan found no session, because its date was after the imported ones; with a nearer date it passed.
An earlier run found that the import had lost its data file. That file is now `Data/Seeding/Fixtures/providers.json`, outside the public folder.

Good to know:

- The imported activity sessions are within the next 20 days. Choose dates in that time for an activity room.
- A trip needs a tour. The import adds example tours; without one, a guide adds a tour in the partner workspace, or the group goes without a guide.
- The import needs `App:PublicOrigin`, the web folder and the fixture file. `dotnet run` finds them; a published copy started from another folder needs `--webroot` and `--contentRoot`.

