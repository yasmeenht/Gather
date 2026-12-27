# Architecture

Gather is one ASP.NET Core MVC application (.NET 10) with one SQL Server database. There is no separate
front-end project and no build step for JavaScript or CSS.

It is a traditional MVC application: controllers, typed ViewModels, Razor views and forms. All addresses: [addresses.md](addresses.md).

```
Browser ── GET page ─────► Controllers/  or  Areas/Admin/    asks a service, fills a ViewModel, returns a Razor view
   │
   └── POST form ────────► the same controllers             check the form, call a service, redirect to a page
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
| Razor view | Draws the whole page from its ViewModel, with partial views and Tag Helpers | Read the database or decide rules |
| ViewModel (`Models/ViewModels/`) | Holds what one page shows, or what one form sends, with its validation | Know about the database |
| Page script (`wwwroot/pages/<page>/`) | Animations, dialogs, steps, live search | Fetch business data, decide permissions, calculate results |
| Controller | Finds out who is calling, checks the form, calls a service, chooses the view or the redirect | Hold rules |
| Page service (`…PageService`) | Collects what one page shows into its ViewModel | Change data |
| Service | Checks role, room stage and input; changes data in a transaction | Know about HTML |
| `Middleware/` | The security header, the log of failed and slow requests and maintenance mode, before a request reaches a controller | |
| `Data/Seeding/` | First admin, demo places, demo rooms. Runs at start-up or by a command, never from a page | |
| EF Core configuration | Table names, relationships, unique rules, check constraints | |

**Forms without a page flash.** A form with `data-swap="#app"` is sent by `assets/gather-forms.js`. The server answers with an
ordinary page, and the script puts the new `#app` in place of the old one. Without JavaScript the same form is an ordinary post.
Slow parts, such as a text from the AI, are partial views that load after the page (`data-load`).

If a page hides a button, the service still refuses the action. The page is a convenience; the server is the rule.

## Room stages

`RoomStageGuard` is the only list of allowed moves:

```
setup ──► prefs ──► recs ──► vote ──► final ──► done
   └────────────────────────────────► final          event rooms only, when the customer confirms the approved version
```

(`setup → recs` is also allowed.) A stage never moves backwards. A revote opens a new round inside `vote`.

## Things that protect the data

- **Locks:** `RoomLock` and SQL `UPDLOCK` stop two people changing the same room, offer or request at once.
- **Unique indexes** are the last defence: one ballot per member per round, one live request per room and partner.
- **Row versions** detect that a session or a room changed while someone was looking at it (HTTP 409).
- **The top 3 is saved once.** It is never recalculated for a room that has one.

## AI helpers

Every AI call goes through `Services/Ai/`. `AiTextClient` and `WishReader` try the main model, then the backup.
`WishText` drops sentences that try to give the model orders. `AiDiagnostics` counts how each try
ended (feature, main or backup, result). It keeps numbers only, in memory, and starts again from zero at every restart.
More: [ai-features.md](ai-features.md).

## Front-end files

| File in `wwwroot/assets/` | Used for |
|---|---|
| `gather.css` | The design system: colours, type, buttons, cards, fields. `_Layout` loads it on every page |
| `fonts.css`, `fonts/` | The three font families, served by Gather itself |
| `scenes.css` | The larger shared scenes (covers, polaroids, timelines) of the public, sign-in and member pages |
| `shared-pages.css` | The few rules only the member pages share |
| `planning-pages.css` | Extra styles shared by the planning pages |
| `memory-pages.css` | Extra styles shared by gallery, archive and profile |
| `design-base.css` | Extra styles of the partner pages and the admin area |
| `photo-state.js` | Shows a picture when it has loaded, or its replacement when it is missing |
| `gather-forms.js` | Sends forms and swaps the part of the page they change; loads the slow parts |
| `page-dialog.js`, `confirm-dialog.js`, `provider-dialog.js` | Dialogs, the "are you sure?" box, the details of a partner or place |
| `nav-avatar.js`, `plan-messages.js` | The picture and the bell in the top bar |
| `page-motion.js` | Page transitions and confetti |

A page's own folder holds only what that page needs: `wwwroot/pages/vote/vote.js` and `vote.css`.
Load order: `gather.css`, then `scenes.css` if the page needs it, then the shared file, then the page's own CSS. A later file can override an earlier one.
For small screens use `max-width` 900, 760 or 560 px (tablet, large phone, phone); other values only where a page really needs one.
Use the colour names of `gather.css` (`var(--ink)`), not written-out colours.

**Scripts:** the security header blocks scripts written inside a page and attributes such as `onclick`. Put code in a file, and data in `data-…` attributes.
A test (`SecurityHeadersTests`) finds violations.

**Live updates:** the Event Studio uses SignalR only to say "something changed". The page then loads again with the usual access check, and also looks by itself
every 15 seconds, so nothing depends on the connection.

**All data comes from the server.** No page contains sample data or saves only in the browser. The demo places for the import command
(`--import-demo-providers`) are in `Data/Seeding/Fixtures/providers.json`, outside the public folder.
