# Gather

Gather helps a group of friends turn "we should go somewhere" into one plan everyone voted for.
Each member shares when they're free, their budget and what they like. Gather finds places that fit
everyone, the group votes in secret, and the manager locks the final plan. Creating a Gather is free
for groups; places and partners pay a subscription to be listed.

Graduation project · Amman, Jordan · ASP.NET Core MVC on .NET 10.

## Why I built it this way

> TODO (Yasmeen): write this section in your own words: the problem, who it is for, and the main
> decisions (rules before AI, anonymous votes, one shortlist per room).

## Features by role

| Role | What they can do |
|---|---|
| **Visitor** | Homepage story, How it works, Town (public places), pricing, register with email verification |
| **Group member** | Join by invitation, add preferences (dates, hours, budget, interests, setting), see the top 3 and *why*, vote in secret, see the final plan, share it, add it to a calendar, upload photos to the shared album, archive and profile |
| **Room manager** | Everything a member can do, plus create the room, invite and cancel invitations, continue without pending invitees, find the top 3 once, see the compromise assistant and fairness note, run a revote, lock the final plan, send requests to partners (and withdraw them), accept offers |
| **Partner** (restaurant, activity, guide, events) | Apply, build a listing (wizard, opening hours, photos, menu or sessions), subscribe, answer group requests, send event offers, use the AI listing draft |
| **Admin** | Users, rooms, partners and places, reports (with an AI triage suggestion), statistics with the AI health card, settings that are really enforced, maintenance mode. Admins never take part in rooms. |

## Tech stack

- ASP.NET Core MVC (.NET 10), Razor views and plain JavaScript pages (no front-end framework)
- Entity Framework Core 10 with SQL Server LocalDB (code-first migrations in `MasterpieceMVC/Data/Migrations`)
- ASP.NET Core Identity (required email confirmation; an Admin role; partner and room roles are stored with the partner and room records)
- Groq (OpenAI-compatible chat API) for the optional AI features, always with a rule-based fallback
- xUnit tests with SQLite in memory (`MasterpieceMVC.Tests`)

## Setup (step by step)

> Checked on a brand-new database on 23 Dec 2026 (C16, automated browser run; see
> [docs/fresh-install.md](docs/fresh-install.md)). Use that page to repeat it without touching your development data.

1. Install the .NET 10 SDK and Visual Studio 2022+ with the *ASP.NET and web development* workload
   (it includes SQL Server LocalDB).
2. Clone the repository and open `Masterpiece-MVC.sln`.
3. Set the user secrets for `MasterpieceMVC` (names only here, never commit values):
   - `ConnectionStrings:Gather`: the LocalDB connection string
   - `AdminSeed:Email`, `AdminSeed:Password`, `AdminSeed:FullName`: the first admin, created at start-up
   - `Ai:Groq:ApiKey`: optional. Without it every AI feature uses its rule-based fallback.
   - `Demo:Password`: only needed for the demo seeder
   - `Smtp:Host`, `Smtp:Port` (465 or 587), `Smtp:Username`, `Smtp:Password`, `Smtp:From`: production only.
     In Development, emails are written to `MasterpieceMVC/App_Data/mail` instead of being sent.

   In a terminal opened in the project folder (choose your own values; the password needs 8 characters with an upper-case letter, a lower-case letter and a digit):

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Gather" "Server=(localdb)\MSSQLLocalDB;Database=Gather;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True" --project MasterpieceMVC
   dotnet user-secrets set "AdminSeed:Email" "admin@example.com" --project MasterpieceMVC
   dotnet user-secrets set "AdminSeed:Password" "<your password>" --project MasterpieceMVC
   dotnet user-secrets set "AdminSeed:FullName" "Admin" --project MasterpieceMVC
   ```
4. Restore the EF tool once (`dotnet tool restore`), then create the database:
   `dotnet ef database update --project MasterpieceMVC`.
   If Visual Studio is running the app, add `--configuration Release` so the build does not hit the locked Debug files.
   The migrations add the 8 cities and the preference tags.
5. Run the app from Visual Studio (or `dotnet run --project MasterpieceMVC`) and open `http://localhost:5224`.
6. Optional demo places and partners: `dotnet run --project MasterpieceMVC -- --import-demo-providers` (then it exits).
7. Optional demo rooms (Development only): `dotnet run --project MasterpieceMVC -- --seed-demo`.
   It prepares rooms at each stage through the real planning services, then exits.

**First visit.** Register with any address, then open the newest file in `MasterpieceMVC/App_Data/mail` to read the
six-digit code. Enter it together with the password you want. The admin signs in on the same login page and opens `/admin`.

**If something goes wrong**

| You see | Do |
|---|---|
| "Could not copy … the file is in use" | The app is running in Visual Studio. Stop it, or add `--configuration Release` |
| "Cannot open database" | Step 4 was not run, or the connection secret has another name |
| No code after registering | Look in `App_Data/mail`. Only 12 sign-ups an hour are accepted from one network: later ones get no code and no account, so register again after an hour ([limits](docs/configuration.md#email)) |
| No places in the top 3 | Run step 6, and use dates and a budget that fit (from 25 JD in Amman) |

## Email (SMTP)

| Environment | What happens |
|---|---|
| Development (default) | Emails are written as files to `MasterpieceMVC/App_Data/mail` (verification codes, invitations). Old files are cleaned up automatically. Nothing is sent. |
| Development with `Smtp:Enabled = true` | Real delivery through the SMTP settings below, for testing a real mailbox. |
| Production | Always SMTP. The app refuses to start if a setting is missing, so mail is never silently written to disk. |

Settings, kept in user secrets or the server's environment, never in the repository:
- `Smtp:Host`: a DNS host name.
- `Smtp:Port`: 465 (TLS from the start) or 587 (STARTTLS required). Any other port is refused.
- `Smtp:Username`, `Smtp:Password`, `Smtp:From`.

Real SMTP credentials are tracked separately and have not been configured in this project yet.

## Running tests

```
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"
```

- The default run uses SQLite in memory and needs no database.
- Tests whose names contain `LocalDb` need the LocalDB instance.
- The live AI accuracy test is skipped unless `GATHER_LIVE_AI=1` is set. Simulated AI tests check the
  validation and fallbacks, not the real model's accuracy.

## Architecture

```
Controllers/        MVC pages: GET shows a page, POST saves a form
Areas/Admin/        admin pages (AdminControllerBase: admins only)
Services/           business rules, one folder per area:
  Accounts  Rooms  Matching  Ai  Partners  Requests  Memories  Admin  Email
Middleware/         maintenance mode
Data/               GatherDbContext, configurations, migrations, Seeding/ (first admin, demo data)
Models/             entities, DTOs and ViewModels
Views/              Razor views; wwwroot/pages/<page>/ holds each page's JS and CSS
wwwroot/assets/     shared scripts and styles (fonts.css, shared-pages.css, gather-forms.js, page-dialog.js, ...)
```

More: [docs/architecture.md](docs/architecture.md).

**Request lifecycle.** A controller action checks who the caller is, asks a service, and gives a ViewModel to a Razor view,
which draws the page. A change is a form post: the controller checks the form, calls a service and redirects
(Post/Redirect/Get). Services hold the rules (stage guards, role checks, transactions) and talk to EF Core.

**Planning flow.** Create room → invite → join → preferences → (manager) find the top 3 → secret vote
→ lock the final plan → album and archive. Each step is guarded by the room's stage on the server.

## Database overview

56 tables. The main groups are:
- accounts (Identity)
- rooms (members, invitations, preferences, slots)
- matching (candidates, recommendations, ranking runs)
- voting (rounds, ballots)
- partners (listings, menus, activities, sessions, hours, photos, subscriptions)
- requests, messages and event offers
- memories (albums, photos, posts)
- admin (reports, site settings)

## AI design: "AI proposes, C# decides"

- C# collects the facts and does all filtering and rule scoring. From the members' wishes the AI may only adjust how
  much each of six parts counts, by 5 points at most. C# then scores every option, orders them and writes the reasons.
  See [docs/recommendation-scoring.md](docs/recommendation-scoring.md).
- Every AI answer is parsed as JSON and checked:
  - only known fields and values
  - short, safe text with no contact details or links
  - placeholders that C# fills in
- Anything that fails the checks is replaced by a template or the rule-based result.
- Private data is not sent: member notes, names, emails and phone numbers stay on the server.
- Each AI call has a main and a backup model (`Ai:Groq:Models`), at most 8 s per attempt and 15 s in total
  (`Ai:AttemptSeconds`, `Ai:TotalSeconds`). After that, the rule-based answer is used.
- Per-user hourly limits are kept in memory (they reset when the app restarts).
- With AI off, or no key, every feature still works through its fallback. The admin AI health card shows:
  - how often fallbacks happen;
  - how often the backup model was needed;
  - answers and failures since the app last started;
  - the current setup (on/off, key yes/no, number of models, time limits; never the key or the model names).
- Measured accuracy and its limits: [docs/ai-benchmark.md](docs/ai-benchmark.md).
- Features:
  - reading wishes and adjusting priorities
  - "Why these options"
  - compromise assistant
  - final-plan brief
  - plan in a sentence
  - wish preview
  - listing draft
  - memory recap
  - fairness note
  - report triage

  Describe-it search is built but deferred from this release.

## Security notes

- Email verification is required before sign-in. Accounts must be active. The password is saved only together with the right code.
- Strict role separation: admins never take part in rooms, and partners only see their own data.
- Votes are anonymous. Only totals are shown, after everyone has voted.
- Preferences are locked after submission.
- Antiforgery on every state-changing request, and output escaping in page scripts.
- Partner photos are stored privately and served through an authorizing controller.
- Current rules: [docs/security.md](docs/security.md). Audit history: `docs/Gather-Security-Audit.md`.

## Known limitations

- **Required and still open:** real email delivery (no SMTP account yet) and a protected server for Jitsi video calls.
  Video calls and the weekly digest are built, tested without outside services, and switched off.
- AI usage limits and the mail cooldown are kept in one server's memory, so Gather must run on one server.
- Describe-it search (Q10) is built but switched off for this release.
- Open decisions and defects: [docs/limitations.md](docs/limitations.md).

## More documentation

The full index, including what is current and what is history: **[docs/README.md](docs/README.md)**.

| Document | What it covers |
|---|---|
| [docs/backend-explained.md](docs/backend-explained.md) | The backend in plain words: request flow, folders, matching, security rules |
| [docs/ai-benchmark.md](docs/ai-benchmark.md) | Live AI accuracy results and their limitations |
| [docs/fresh-install.md](docs/fresh-install.md) | Proving the setup on an empty, separate database (C16) |
| [docs/Gather-Security-Audit.md](docs/Gather-Security-Audit.md) | Security review and open items |
| [docs/business-cycles.md](docs/business-cycles.md) | The 15 things users can do, from start to finish |
| [docs/addresses.md](docs/addresses.md) | All pages and form actions and who may use them |
| [docs/database.md](docs/database.md) | Tables, relationships and database rules |
| [docs/configuration.md](docs/configuration.md) | Settings, email and deployment checklist |
| [docs/testing.md](docs/testing.md) | Running and adding tests |
| [docs/limitations.md](docs/limitations.md) | Open decisions and unfinished work |
| [docs/demo-guide.md](docs/demo-guide.md) | The 12-minute demo |
| [docs/CHANGELOG-day-v2.md](docs/CHANGELOG-day-v2.md) | What changed on this branch and how it was tested |

## Credits and AI-assisted development

> TODO (Yasmeen): describe honestly how you used AI assistants (Claude and Codex) and what you
> designed, reviewed, tested and decided yourself.
