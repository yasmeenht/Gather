# Gather demo scenario (Batch 12)

> **Superseded.** The current demo has eight rooms: use [demo-guide.md](../../demo-guide.md). Kept as history.

A ready-made, isolated demo for the backend follow-up. It runs on its own database, **GatherBatch12Demo**,
on the machine's SQL Server service (`localhost`, Windows sign-in). It does not touch the development database,
LocalDB or Rooms 20–22. Everything in it was created through the app's real flows: sign-up with an email code, a
partner application approved by an admin, hub setup, the room wizard, preferences, AI top 3, voting, a guide request,
and an event brief with an offer.

## Start it

```powershell
powershell -ExecutionPolicy Bypass -File %USERPROFILE%\GatherDemo\start-demo.ps1
```

Then open http://localhost:5299. (From Claude Code, the local `gather-demo` launch configuration does the same.)
Port 5299 must be free. The app build lives in `%USERPROFILE%\GatherDemo\app`. Pages and scripts come straight
from this repository's `wwwroot`, so the demo always shows the current frontend. Uploads and the email sink are in
`%USERPROFILE%\GatherDemo\root\App_Data` (codes from "emails" are in `mail\`).

## Accounts

All passwords are the same. They are stored only in `%USERPROFILE%\GatherDemo\kit\demo-accounts.json`, which is
outside git. Never paste them into chat, commits or reports.

| Role | Name | Email |
|---|---|---|
| Room manager | Maha Manager | demo-maha@example.test |
| Member | Ana Haddad | demo-ana@example.test |
| Member | Basel Saleh | demo-basel@example.test |
| Member (not answered yet) | Cida Nasser | demo-cida@example.test |
| Admin | Adam Admin | demo-admin@example.test |
| Tour guide (North Trails Guiding, Irbid) | Gina Guide | demo-guide@example.test |
| Event organiser (Bright Day Events, Amman) | Eli Organiser | demo-events@example.test |

The 26 demo partners (restaurants, activities, guides, organisers) come from `--import-demo-providers`.

## Walkthrough (about 10 minutes)

1. **Room 1, "Friday dinner in Amman": collecting answers.** Sign in as Maha. Ana (15 JD) and Basel (22 JD) have
   submitted. Maha has a draft. Cida joined but hasn't answered. Open *Add preferences → Budget*: the card shows the
   **group limit, 15 JD**, and "2 of 4 answered". No one else's budget is shown, and moving Maha's slider does not
   change the limit. *Location* starts at "Anywhere in Amman" / "Any distance" and says plainly that distance is not
   used to filter places.
2. **Room 2, "Thursday dinner — vote now": voting.** The top 3 are already saved (ranked by AI, all in Amman, within
   1.5× the lowest budget). Ana has voted. Vote as Maha (and Basel), then lock the plan to show the final page.
3. **Room 3, "North Jordan day trip": locked trip with a guide request.** The final plan is Mar Elias
   Archaeological Site (Ajloun). Maha asked North Trails Guiding to guide two people in English. Sign in as Gina:
   *Trip requests (1)* → start and confirm, and reply. Back as Maha, the request shows as confirmed with the reply.
4. **Room 4, "Lina's graduation party": event offers.** The wizard asked for the date, total budget (350 JD) and
   **guests (14)**, with nothing pre-filled. The brief went to every published organiser. Bright Day Events sent
   "Garden celebration + photographer" for **280 JD**. As Maha, open the room's offers board → *Accept version 1* →
   the plan locks and the final page shows the organiser and what the offer includes. (Ana can see the offer but
   can't accept it; only the manager can.)
5. **Admin.** Sign in as Adam: the partner applications (both approved) and subscriptions (free month active).

## Known limits to mention

- Event plans have no "Share the plan" block or calendar file (`/final-plan/{room}/calendar.ics` returns 404 for
  event rooms). The page hides the block, so there is no broken link. This is a backend gap.
- A guide's partner name starts as the person's name ("Gina Guide") until the profile is saved. The approval
  notice in the hub still says "approved: Gina Guide".
- Demo data has only 5 restaurants (4 in Amman, 1 in Irbid). Rooms in other cities get an honest "nothing fits" message.
- Room 1's top 3 is generated live. With AI switched off or unreachable, Gather ranks with its own rules and says so.

## Rebuild from scratch

Only touches GatherBatch12Demo. Stop the demo app first.

```powershell
$env:ISODB = "GatherBatch12Demo"; dotnet %USERPROFILE%\GatherDemo\isodb\isodb.dll recreate
```

```powershell
dotnet %USERPROFILE%\GatherDemo\app\MasterpieceMVC.dll --environment Development --contentRoot %USERPROFILE%\GatherDemo\root --webroot %USERPROFILE%\Desktop\Masterpiece-MVC\MasterpieceMVC\wwwroot "--ConnectionStrings:Gather=Server=localhost;Database=GatherBatch12Demo;Trusted_Connection=True;TrustServerCertificate=True" --import-demo-providers
```

Then start the demo, delete `kit\state-*.json` and `kit\demo-accounts.json` (a new password is generated), and run
`powershell -ExecutionPolicy Bypass -File %USERPROFILE%\GatherDemo\kit\run.ps1 demo_seed.py`. Room dates are
relative to the day you seed (+4, +6, +8 and +12 days). `demo_check.py` then screenshots every stop into
`kit\shots\` without changing anything.
