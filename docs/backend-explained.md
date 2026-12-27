# Gather's backend, explained simply

A first read for a new developer. The wider picture is in [architecture.md](architecture.md). It assumes you know basic C# and MVC, but not this codebase.

## 1. The big picture in one sentence

The browser asks a **controller**; the controller asks a **service**; the service applies the
rules and talks to the database through **EF Core**; the controller puts the answer in a **ViewModel**
and a **Razor view** draws the page.

```
<form method="post" asp-controller="Voting" asp-action="Cast" asp-route-id="5">   (Razor adds the antiforgery token)
   ▼
Controller  (Controllers/VotingController.cs)   who is asking? is the form valid?
   ▼
Service     (Services/<Area>/...)               the rules: stage checks, roles, transactions
   ▼
GatherDbContext (Data/)                         EF Core → SQL Server
   ▼
Redirect to the page (GET) → ViewModel → Razor view
```

Why this split: controllers stay thin and easy to read, and the rules live in one place that the
tests can call directly, without a browser.

## 2. Where things live

| Folder | What is inside | Example to open first |
|---|---|---|
| `Controllers/` | The pages (`GET`) and the forms (`POST`) | `VotingController.cs` |
| `Models/ViewModels/` | What a page shows, and what a form sends with its validation | `Voting/VotingViewModel.cs` |
| `Views/` | Razor views: one folder per controller, shared parts in `Shared/` | `Voting/Index.cshtml` |
| `Areas/Admin/` | Admin pages; every controller inherits `AdminControllerBase` (admins only) | `AdminControllerBase.cs` |
| `Services/Rooms` | Rooms, preferences, voting, final plan, share brief, video calls (`JitsiMeetings`) | `RoomService`, `VotingService`, `PlanBriefService` |
| `Services/Matching` | Finding and scoring places | `CandidateService`, `GroupScorer`, `RecommendationService` |
| `Services/Ai` | Everything that talks to the AI, and its fallbacks | `WishReader`, `AiTextClient`, `AiResponseValidator` |
| `Services/Partners` | Partner applications, listings, subscriptions, the partner hub | `PartnerApplicationService` |
| `Services/Requests` | Requests to partners, messages, notifications (events: `Services/Events`) | `RequestService` |
| `Services/Admin` | Admin screens, reports, AI health | `AiHealthService` |
| `Services/Email` | Sending mail (file in development, SMTP in production), the weekly summary (`WeeklyDigest`, checked every five minutes by a background worker) | `GatherSecurity` |
| `Data/` | `GatherDbContext`, table configurations, migrations, seeders | `GatherDbContext.cs` |
| `Models/` | Entities (tables) and DTOs | `Entities/Rooms/Room.cs` |

## 3. Follow one request: casting a vote

1. The vote button is in an ordinary form. It posts the option and the round to `/Voting/Cast/{room}`, with the antiforgery token.
2. `VotingController.Cast` reads the signed-in user id (never an id from the form) and calls `VotingService`.
3. `VotingService` checks that:
   - the caller is a **joined member** of this room (admins and partners never are);
   - the room is in the **vote** stage (`RoomStageGuard`);
   - the round is still **open**. A member can change the vote until it closes.
4. It stores one ballot for each member and round; a second vote replaces the first. The page only ever receives **totals and who has voted**, never who chose
   what. That is how voting stays anonymous.
5. The controller writes a short message in `TempData` and redirects to `/Voting/Index/{room}`, which draws the new state.
   This is Post/Redirect/Get: pressing F5 cannot vote twice.
6. When everyone has voted, the totals are revealed and the manager can lock the winner.

The same pattern (form → controller → member check → stage check → change → redirect) repeats across the app.

## 4. How the top 3 is chosen ("AI reads, C# decides")

1. `CandidateService` asks SQL for places that fit the room's **city, opening hours and lowest budget** (strict, required fee
   included) on days when everyone is free, and drops places too far from a shared starting point. This filtering is plain C# and SQL, never AI.
2. `GroupScorer` gives every member one satisfaction value for each candidate, and the group a score from them (70% average, 30% lowest).
3. `OptionRanking` keeps the best three. No AI is involved here: it only read the wishes earlier, and the members confirmed them (full calculation: [recommendation-scoring.md](recommendation-scoring.md)).
4. The result is **saved once** (`RankedBy` is `rules`; older results can still say `groq`). Members always see the saved
   top 3; it does not change under them.

The points, the order and the reasons always come from C#. Only results saved before
22 Dec 2026 can hold points given by the AI.

Private data (names, emails, phone numbers, member notes) is not sent to the AI.

## 5. Security rules you should be able to explain

| Rule | Where it is enforced |
|---|---|
| Email must be verified before sign-in | `AccountService`, Identity options |
| Admins never take part in rooms; partners only see their own data | `RoleFilters`, `AdminControllerBase`, service checks |
| Votes are anonymous | `VotingService` returns totals only |
| Preferences are locked after submission | `PreferenceService` |
| Every change needs the antiforgery token | global filter; the form Tag Helper adds the token |
| Partner photos are private | `HubPhotosController` checks the owner before serving |
| Admin AI health never shows the API key or model names | `AiHealthService` (`AiSetupDto` has only yes/no and counts) |

## 6. Two flows worth knowing

- **Event rooms** ("other" type). The customer asks organisers (`EventBriefService`) and builds the event with each of them in
  a studio (`StudioService`): versions in turns, prices counted by `StudioBasket`. `StudioService.ConfirmAsync` confirms one version and
  moves the room to the final stage. `PlanBriefService` then builds the share message and the calendar file: organiser, date, time and place.
  It never shows the price, because guests read it too.
- **Tour guides** can give a public or business name when they apply. If they leave it empty, their
  own name is used. The approval notification uses that name.

## 7. How it is tested

- `MasterpieceMVC.Tests`: about 620 xUnit tests on SQLite in memory. They call the services, and for the access rules the real MVC controllers.
  Run them with:
  `dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"`
- Tests named `LocalDb` need a real SQL Server and are left out of the normal run.
- Browser journeys (Playwright, outside the repo) ran on a separate copy of the database: guide,
  events, preferences, admin, and every page at 375, 768 and 1440 px.
- The AI accuracy numbers and their limits are in `docs/ai-benchmark.md`.

## 8. Questions you may be asked, with short answers

- **Why not let the AI choose the place?** It can invent places or ignore the budget. C# filters,
  scores and orders the options. The AI only turns a wish into words from a fixed list, and the member confirms them.
- **What happens when Groq is down?** The top 3 works as usual, because no AI is needed for it. Wishes are read by simple rules instead. The admin AI health card shows how
  often this happens and how often the backup model was needed.
- **Why save the top 3?** So everyone votes on the same list, and it does not change while the group decides.
- **How do you stop one person voting twice?** One ballot per member per round. A second vote replaces the first, and a unique
  index in the database protects the rule.
