# Architecture

Gather is one ASP.NET Core MVC application (.NET 10) with one SQL Server database. There is no separate
front-end project and no build step for JavaScript or CSS.

All `/api` addresses: [api.md](api.md).

```
Browser ── page request ──► Controllers/            returns a Razor view (the page shell)
   │
   └── fetch /api/... ────► Controllers/Api/        returns small JSON objects (DTOs)
                            Areas/Admin/            the same two jobs, admins only
                                 │
                                 ▼
                            Services/<area>/        all business rules
                                 │
                    ┌────────────┼─────────────┐
                    ▼            ▼             ▼
              GatherDbContext  Groq (AI)   email files / SMTP
                    ▼
               SQL Server
```

## What each layer may do

| Layer | Does | Does not |
|---|---|---|
| Razor view | Page frame, links to CSS and scripts | Load business data |
| Page script (`wwwroot/pages/<page>/`) | Calls the API, draws the page, shows loading, empty and error states | Decide permissions or calculate results |
| Controller | Finds out who is calling, calls one service, returns its answer | Hold rules |
| Service | Checks role, room stage and input; changes data in a transaction | Know about HTML |
| `Middleware/` | Maintenance mode, before a request reaches a controller | |
| `Data/Seeding/` | First admin, demo places, demo rooms. Runs at start-up or by a command, never from a page | |
| EF Core configuration | Table names, relationships, unique rules, check constraints | |

If a page hides a button, the service still refuses the action. The page is a convenience; the server is the rule.

## Room stages

`RoomStageGuard` is the only list of allowed moves:

```
setup ──► prefs ──► recs ──► vote ──► final ──► done
   └────────────────────────────────► final          event rooms only, when an offer is accepted
```

(`setup → recs` is also allowed.) A stage never moves backwards. A revote opens a new round inside `vote`.

## Things that protect the data

- **Locks:** `RoomLock` and SQL `UPDLOCK` stop two people changing the same room, offer or request at once.
- **Unique indexes** are the last defence: one ballot per member per round, one live request per room and partner.
- **Row versions** detect that a session or a room changed while someone was looking at it (HTTP 409).
- **The top 3 is saved once.** It is never recalculated for a room that has one.

## AI helpers

Every AI call goes through `Services/Ai/`. `AiTextClient` and `AiRanker` try the main model, then the backup.
`WishText` drops sentences that try to give the model orders. `AiDiagnostics` counts how each try
ended (feature, main or backup, result). It keeps numbers only, in memory, and starts again from zero at every restart.
More: [ai-features.md](ai-features.md).

## Front-end files

| File in `wwwroot/assets/` | Used for |
|---|---|
| `fonts.css` | The three font families, once for the whole site |
| `shared-pages.css` | Base styles shared by the member pages |
| `planning-pages.css` | Extra styles shared by the planning pages |
| `memory-pages.css` | Extra styles shared by gallery, archive and profile |
| `page-art.js` | The drawn icons and the fallback pictures (`window.GatherArt`) |
| `api.js` | Sends requests with the antiforgery token |
| `room-actions.js` | Decides the one next action of a room for Dashboard, Rooms and the room page |
| `plan-waiting.js`, `empty-state.js`, `confirm-dialog.js` | Waiting cards, empty and error cards, the "are you sure?" box |
| `page-helpers.js` | Shared `GatherPage` helpers: safe text, photos with initials as fallback, prices, unavailable notices |
| `plan-context.js` | `GatherOptionFacts`: the reasons, price notes and comparison table of the options, made only from facts the whole group may see |
| `app-state.js` | Keeps an unfinished create-room draft for this browser tab |
| `design-base.css` | Base styles of the partner pages and the admin area |
| `providers-store.js`, `providers-ui.js` | Partner data from the server, partner cards, reservation and event-offer screens |
| `provider-hub.js`, `partner-applications.js` | The partner hub and applications |

A page's own folder holds only what that page needs: `wwwroot/pages/vote/vote.js` and `vote.css`.
Load order in a view: shared CSS first, page CSS after it, so a page can override a shared rule.

**All data comes from the server.** No page contains sample data or saves only in the browser. The demo places for the import command
(`--import-demo-providers`) are in `Data/Seeding/Fixtures/providers.json`, outside the public folder.

### Two bigger pages

| Where | Files | Start with |
|---|---|---|
| Partner workspace, `wwwroot/pages/partners/workspace/` | One file per tab or job: `landing`, `application-wizard`, `status`, `setup`, `profile`, `menu`, `activity`, `services`, `offers-and-requests` … | `store.js` (the state), `workspace.js` (the tabs), then `shell.js` (draws the page) |
| Admin, `wwwroot/pages/admin/shared/` | `admin-core.js` helpers and drawing · `admin-state.js` filters and dialogs · `admin-data.js` loading · `admin-workspace.js` menu and partners · `admin-navigation.js` starts the page | `admin-core.js`, then the page's own script, for example `users/users.js` |
