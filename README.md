<p align="center">
  <img src="docs/images/logo.svg" width="84" alt="Gather logo">
</p>
<h1 align="center">Gather</h1>
<p align="center">From "we should go somewhere" to one plan the whole group voted for.</p>

![Gather homepage](docs/images/home.jpg)

Gather is a web application for planning a group outing in Jordan. Each person says when they are free, what they can spend and what
they enjoy. Gather finds real options that fit everyone, the group votes in secret, and the result becomes one final plan.

It is a graduation project for Orange Coding Academy, built with ASP.NET Core MVC on .NET 10.

## Project Documentation & Presentation

| | Word / PowerPoint | PDF |
|---|---|---|
| **Project documentation** (40 pages) | [Gather-Project-Documentation.docx](docs/final-deliverables/documentation/Gather-Project-Documentation.docx) | [Gather-Project-Documentation.pdf](docs/final-deliverables/documentation/Gather-Project-Documentation.pdf) |
| **Project presentation** (8 slides) | [Gather-Presentation.pptx](docs/final-deliverables/presentation/Gather-Presentation.pptx) | [Gather-Presentation.pdf](docs/final-deliverables/presentation/Gather-Presentation.pdf) |

This README, the documentation, the presentation and the guides in `docs/` describe the **present version** of Gather.

| Branch | Code |
|---|---|
| [`claude/project-thread-16hg5y`](https://github.com/yasmeenht/Gather/tree/claude/project-thread-16hg5y) | The present version, with guided tours, the Event Studio, the new partner workspace and Insights |
| `main` | The code as it was submitted. The present version is not merged into it yet |
| `submission/final` | The submitted version, with its own documentation |

The diagrams and screenshots used in them are in [docs/final-deliverables/assets](docs/final-deliverables/assets).
Technical guides: [documentation index](docs/README.md). How the project was planned and built: [project history](docs/history/README.md).

## The problem and the solution

Group plans often die in a chat. Dates clash, nobody wants to say what they can afford, and the loudest person decides.

| Problem | What Gather does |
|---|---|
| Finding a time takes dozens of messages | Everyone marks their free days and hours once, and Gather finds the overlap |
| Budgets are awkward to discuss | A budget stays private. The lowest one is a strict limit, and no page says whose it is or how much |
| Too many suggestions, no decision | The group gets at most three options that already fit, with reasons |
| Votes follow the first opinion | Votes are secret. Only totals appear, after the last vote |
| The plan gets lost | The final plan has a share message, a calendar file and a shared album afterwards |

## Who it is for

| Role | What they can do |
|---|---|
| **Visitor** | Explore the site and public places, and register with a verified email |
| **Group member** | Join a room, answer preferences, vote, see the plan, and add photos to the album |
| **Room manager** | Also creates the room, invites people, asks for the top 3, opens the vote, locks the plan and contacts partners |
| **Partner** (restaurant, activity, guide or event organiser) | Apply, subscribe, publish a page, answer groups, plan the calendar, agree on events in the Event Studio, and read Insights ([guide](docs/partner-guide.md)) |
| **Administrator** | Approve partners, manage users, rooms and places, answer reports, and see statistics and settings. Administrators never take part in rooms |

## Business model

![Business Model Canvas of Gather](docs/images/business-model-canvas.png)

Groups plan for free and partners pay a subscription (example prices). Paying never improves a score or a vote.
Online payment is not built yet: an administrator activates each subscription.

## How a plan is made

**Create a room → invite → answer preferences → top 3 → secret vote → final plan → album**

A trip is a complete tour with its guide, and its full price is known before the vote. An **event** works differently: the customer and an organiser
build it together in the **Event Studio**, in turns, until both approve the same version. Guests are invited afterwards.

| Preferences | Top 3 |
|---|---|
| ![A wish in the member's own words](docs/images/preferences.jpg) | ![The best match for a group](docs/images/top-3.jpg) |
| **Voting** | **Final plan** |
| ![Totals after the last vote](docs/images/voting.jpg) | ![The locked plan](docs/images/final-plan.jpg) |
| **Dashboard** | **Shared album** |
| ![Rooms that need an action](docs/images/dashboard.jpg) | ![An album after the outing](docs/images/shared-album.jpg) |
| **Event Studio** | **Partner Insights** |
| ![A customer and an organiser build an event](docs/images/event-studio.jpg) | ![Twelve months of requests](docs/images/insights.jpg) |
| **Partner workspace** | **Administration** |
| ![The overview of a restaurant](docs/images/partner-workspace.jpg) | ![The administration dashboard](docs/images/administration.jpg) |

Every page also has a phone layout:

![Gather on a phone](docs/images/phone.jpg)

The screenshots show the real application with fictional people and example businesses. A protected demonstration copy with the same kind of
invented data is online for evaluators.

## Technology

| Part | Used |
|---|---|
| Web | ASP.NET Core MVC, Razor views, forms with server validation, and plain JavaScript for movement and dialogs |
| Data | SQL Server, Entity Framework Core 10 (code first): 66 tables, 21 migrations |
| Live updates | SignalR, only to say that an Event Studio changed |
| Accounts | ASP.NET Core Identity with email verification |
| AI (optional) | Groq API with a main and a backup model |
| Tests | xUnit with SQLite in memory, and SQL Server LocalDB for simultaneous actions |

## Architecture

```
Browser ──► Controller ──► Service ──► EF Core ──► SQL Server
               │
               └──► ViewModel ──► Razor view ──► HTML
```

- **Controllers** find out who is calling, check the form and choose the page.
- **Services** hold every rule: roles, room stages, scoring, votes and transactions.
- **ViewModels** carry exactly what one page may show.
- A change is an ordinary form post followed by a redirect, so refreshing a page never repeats an action.

```
MasterpieceMVC/
  Controllers/  Areas/Admin/     pages and form actions
  Services/                      business rules, one folder per area
  Models/                        entities, DTOs and ViewModels
  Data/                          database context, configurations, migrations, demo data
  Views/  wwwroot/               Razor views, styles, scripts and images
  Helpers/  Middleware/          small shared helpers, security header, maintenance mode
MasterpieceMVC.Tests/            automated tests
docs/                            guides and reports
  final-deliverables/            final documentation and presentation
  history/                       plans, design audit, study guides and earlier reports
tools/demo/                      scripts for the prepared demonstration
```

More: [architecture](docs/architecture.md), [database](docs/database.md), [pages and actions](docs/addresses.md).

## What the AI does

The AI suggests and C# decides.

1. C# keeps only options that fit the city, the opening hours, everyone's free time and the lowest budget.
2. If somebody wrote a wish, the AI turns it into words from a fixed list, such as *outdoors* or *not tiring*. The member confirms, corrects or removes them.
3. C# compares the confirmed words with what each partner states, calculates every score, orders the options and writes the reasons.

AI also helps to read wishes and to word a few texts, such as a listing draft or an album recap. If it is slow, wrong or switched off, a
rule or a template answers instead. Account names, emails, phone numbers and private notes are not sent.

On 24 wishes that were never used to improve it, wish reading reached 97.2% precision and 100% recall. The set is too small for a general claim:
see [how it was measured](docs/ai-benchmark.md). More: [AI features](docs/ai-features.md), [scoring](docs/recommendation-scoring.md).

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and SQL Server. The commands use LocalDB, which comes with Visual Studio;
for another SQL Server, change the connection string.

**1. Get the code and the tools**

```powershell
git clone --branch claude/project-thread-16hg5y https://github.com/yasmeenht/Gather.git
cd Gather
dotnet tool restore
```

**2. Set your private values.** They stay in .NET User Secrets on your computer, never in the repository. Choose your own password: at least
8 characters with an upper-case letter, a lower-case letter and a digit.

```powershell
dotnet user-secrets set "ConnectionStrings:Gather" "Server=(localdb)\MSSQLLocalDB;Database=Gather;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True" --project MasterpieceMVC
dotnet user-secrets set "AdminSeed:Email" "admin@example.com" --project MasterpieceMVC
dotnet user-secrets set "AdminSeed:Password" "<your password>" --project MasterpieceMVC
dotnet user-secrets set "AdminSeed:FullName" "Admin" --project MasterpieceMVC
```

**3. Create the database and add example places**

```powershell
dotnet ef database update --project MasterpieceMVC
dotnet run --project MasterpieceMVC -- --import-demo-providers
```

**4. Start** and open `http://localhost:5224`

```powershell
dotnet run --project MasterpieceMVC
```

Register with any address. In development no email is sent: open the newest file in `MasterpieceMVC/App_Data/mail` to read the six-digit
code. The administrator signs in on the same page and then opens `/Admin`.

**Optional: example rooms.** Set `Demo:Password` in the same way, then run `dotnet run --project MasterpieceMVC -- --seed-demo`.
For a year of invented bookings, event studios and statistics, run the same command with `--seed-history`. It takes about a minute, adds
rows only once, and creates `admin@gather.demo` with the same demo password, so use it only on a database for trying things out.

| You see | Do |
|---|---|
| "The file is in use" while building | Stop the running copy, or add `--configuration Release` |
| "Cannot open database" | Run step 3 and check the name in the connection string |
| No places in the top 3 | Import the example places, and choose dates and a budget that fit (from 25 JD in Amman) |

### Optional outside services

| Service | Without it | Settings |
|---|---|---|
| Groq (AI) | Rules and templates answer | `Ai:Groq:ApiKey` |
| SMTP (email) | Emails are written to files in development. Required in production | `Smtp:*` |
| Jitsi (video calls) | Managers paste their own meeting link | `Jitsi:*` |

All names are in [secrets.example.json](docs/secrets.example.json), and the details in [configuration](docs/configuration.md).

## Tests

```powershell
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"
```

Latest result of the present version, 28 December 2026: **622 passed, 0 failed, 2 skipped**. The 72 tests on SQL Server, which also run the
whole application, passed on the same day. What the last round found and fixed: [final QA](docs/reports/final-qa-2026-12-28.md). The skipped tests call the real AI. The filter leaves out tests that need SQL Server LocalDB.
GitHub repeats the tests after every push to the branch of the present version. More: [testing](docs/testing.md).

## Security and privacy

- An email address must be verified, and repeated wrong passwords lock the account for ten minutes.
- The server checks role, room membership and room stage for every action. People outside a room get "not found".
- Every form is protected against cross-site requests.
- Budgets, answers, starting points and individual votes are not shown to other members.
- Photos and partner documents are stored outside the public folder and served only after an access check.
- A security header lets the browser run only Gather's own scripts.
- Secrets, captured emails and uploaded files are excluded from Git.

The rules in detail: [security](docs/security.md).

## Known limitations

- Real email delivery and real video calls are built, but have not been tested with an outside service. Video calls and the weekly email are switched off.
- There is no online payment. An administrator activates subscriptions.
- Distances are straight lines, not travel times.
- AI limits are kept in memory, so the application must run on one server.
- A member cannot close an account or download their own data yet.

The full list: [limitations](docs/limitations.md).

## Author and credits

Developed by **Yasmeen Talafha** ([yasmeenht](https://github.com/yasmeenht)) as a graduation project for Orange Coding Academy, Jordan.

The project was developed with the help of two AI coding assistants, **Claude** (Anthropic) and **Codex** (OpenAI). They were used for
writing code, tests, reviews and documentation. The specifications, decisions and acceptance of the work belong to the author.
Example photos come from Unsplash; their sources are listed in
[photo-sources.json](MasterpieceMVC/wwwroot/assets/img/providers/photo-sources.json).
