# Traditional MVC conversion: rules and tracker

Start: `f3ccc2e` (`finish/day-v2`, tag `gather-v2-working`). Nothing here is pushed or merged into the original branch.

## Environments

| Copy | Folder | Branch | Database | Port |
|---|---|---|---|---|
| Original, for comparison | `%USERPROFILE%\GatherMvc\original\src` | none (exported files) | `GatherMvcOriginal` | 5400 |
| Session A (lead) | `%USERPROFILE%\GatherMvc\a` | `feature/traditional-mvc` | `GatherMvcA` | 5401 |
| Session B | `%USERPROFILE%\GatherMvc\b` | `mvc/session-b` | `GatherMvcB` | 5402 |

Scripts in `%USERPROFILE%\GatherMvc\tools` (`original`, `a` or `b` as the argument): `run.sh`, `stop.sh`, `reset-db.sh`.
`check-original.sh` proves that the user's original is unchanged (read-only). AI is off in every copy.
The three databases start as the same copy of the prepared demo. All test accounts use the password in `tools/test-password.txt`.

## How a converted page works

1. **GET action** on a conventional address (`/Voting/Index/4`) asks the existing service and fills a **typed ViewModel**.
2. **Razor** draws everything: `@model`, `@foreach`, `@if`, partial views, Tag Helpers. No data arrives as JSON.
3. **Every change is a `<form method="post" asp-action="…">`**. The action validates `ModelState`, calls the service, then
   redirects (Post/Redirect/Get). Invalid input shows the same view again with `asp-validation-for` messages.
4. **Messages** travel in `TempData`: `TempData["Toast"]` (short) and `TempData["Notice"]` (stays on the page).
5. **JavaScript** only animates and helps (dialogs, steps, reveal). It never builds business content and never decides rules.
6. **No page flash:** a form with `data-swap="#app"` is sent by `assets/gather-forms.js`, which replaces that part of the page with
   the page the server returned. The same form works as an ordinary post without JavaScript.
   For a small piece of a page an action may return `PartialView`.

### Rules

- Keep the original HTML classes, text, order and animation hooks exactly. CSS files are not edited.
- Services keep the rules. A ViewModel holds what the page shows; controllers stay short. No new patterns, no generic frameworks, simple syntax.
- Every privacy filter of a DTO stays: never put into a ViewModel (or hidden field) anything the old answer did not send to that person.
- Same checks and status codes: outsider 404, member on a manager action 403, antiforgery on every post, `NoStore` where the API had it.
- Row versions, vote rounds and offer versions are posted as hidden fields, and conflicts are explained as before.
- An API action is removed only when a search finds no caller left. Any JSON address that stays is listed below with its reason.

## Addresses

Old addresses answer **301** to the new ones and keep the other query values.

| Old | New |
|---|---|
| `/pages/dashboard/dashboard.html` | `/Dashboard` |
| `/pages/rooms/rooms.html` · `/pages/create/create.html` | `/Rooms` · `/Rooms/Create` |
| `/pages/room/room.html?room=5` · `?join=CODE` | `/Rooms/Details/5` · `/Rooms/Join?code=CODE` |
| `/pages/invite/invite.html?room=5` | `/Rooms/Invite/5` |
| `/pages/preferences/preferences.html?room=5` · `/pages/combine/combine.html?room=5` | `/Preferences/Index/5` · `/Preferences/Combine/5` |
| `/pages/recommendations/recommendations.html?room=5` | `/Recommendations/Index/5` |
| `/pages/vote/vote.html?room=5` · `/pages/final/final.html?room=5` | `/Voting/Index/5` · `/FinalPlan/Index/5` |
| `/pages/messages/messages.html` | `/Messages` |
| `/pages/archive/archive.html` · `/pages/gallery/gallery.html?archive=a-5` | `/Memories/Archive` · `/Memories/Gallery/5` |
| `/pages/profile/profile.html` | `/Profile` |
| `/pages/login…`, `register`, `verify`, `forgot`, `reset` | `/Account/Login`, `Register`, `Verify`, `Forgot`, `Reset` |
| `/pages/partners/partners.html`, `login`, `subscription` | `/Partners`, `/Partners/Login`, `/Partners/Subscription` |
| `/pages/subscription/subscription.html` | `/Pricing` |
| `/pages/features`, `how`, `town`, `home/classic` | `/Home/Features`, `How`, `Town`, `Classic` |
| `/pages/admin/<page>/<page>.html` | `/Admin/<Page>` (`/Admin` = dashboard) |

## Who owns which files

| Session A | Session B |
|---|---|
| **All shared files**: `Program.cs`, `_Layout`, navbars, tab bar, `_ViewImports`, `Views/Shared`, old-address redirects, `assets/api.js`, `page-*.js`, `room-actions.js`, `empty-state.js`, `confirm-dialog.js`, `gather-forms.js`, notifications bell (`plan-messages.js`) | Comparison tests in `%USERPROFILE%\GatherMvc\compare` |
| Dashboard, Rooms (list, create, details, join, invite), Preferences, Combine, Recommendations, Voting, FinalPlan, Messages | Account, Home, Pricing, Profile, Memories (archive, gallery) |
| Reservations, event offers and the brief as the **group** sees them (`providers-ui.js`, `providers-store.js`, `plan-context.js`, `event-rsvp.js`), AI helpers of those pages | Partner area (hub workspace, applications, subscription), the whole Admin area, public organiser profiles (`event-profile.js`) |
| `docs/` | `docs/mvc-conversion-b.md` only |

Session B asks the lead for a change in a shared file and never edits one. Each session commits to its own branch only.

## Tracker

| Page | Session | State | Evidence |
|---|---|---|---|
| Shared architecture | A | done | |
| Dashboard | A | done | 0 pixels differ at 3 widths |
| Voting | A | done | 0 pixels, `vote_flow.py` |
| Rooms list, Details, Join, Invite | A | done | `rooms_flow.py` (47 checks), 0-1 px shifts in the 1440 px room page |
| Create | A | done | 0 pixels at every step and width, `create_pair.py`, `create_flow.py` |
| Combine, Recommendations, event offers | A | done | 0 pixels, `recs_flow.py` |
| Preferences form | A | done | 0 pixels at every step and width, `prefs_pair.py`; same rows in the database, `prefs_flow.py` |
| Final plan, reservations, messages, bell | A | done | 0 pixels (animation strips aside), `final_flow.py` |
| Original baseline and comparison tests | B, A | done | see "Comparison with the original" |
| Account, Home, Pricing | B | done | 0 pixels at 3 widths (homepage compared screen by screen while scrolling); cards: `home_flow.py` |
| Profile, Archive, Gallery | B | done | 0 pixels at 3 widths, every action clicked |
| Partner area | B | done, reviewed by A | see `mvc-conversion-b-pages.md` |
| Admin area | B | done, reviewed by A | 0 pixels at 3 widths on all eight pages |

## Internal APIs

Removed: `RoomsApiController`, `AiApiController`, `ConversationsApiController`, `EventOffersApiController`, `NotificationsApiController`,
`HubApiController`, `MeApiController`, `MemoriesApiController`, `PartnerApplicationsController`, `SubscriptionsController`.
Also removed: `ProvidersApiController` and all `/admin/api/...` addresses. `Controllers/Api/` no longer exists.

Some service rules had an API address but no button in the original either: remove a joined member, replace the invite code, edit a room.
Their addresses are gone; the rules and their tests stay in `RoomService`. The "describe-it" search is still switched off, as decided; its service and tests stay.

The tests that called the API controllers now call the real MVC controllers (`PlanningScenario.Page<T>`), or the service when no page has the action.

## Checkpoints

- 24 Dec 2026: original verified unchanged (13 of 13 checks); worktrees, databases and ports ready.


## Checkpoint: pilot passed (24 Dec 2026)

- Converted: Dashboard (`/Dashboard`), Voting (`/Voting/Index/{id}`), provider details dialog and guide list (`/Providers/Details`, `/Providers/Guides`).
- Shared code: `Helpers/` (PageArt, PageLinks, PageText), `RoomPageController` (toast, notice, Finish), `PlanPageService`, `ProviderCatalog`, `DesignCatalog`, partials in `Views/Shared`, scripts `gather-forms.js`, `page-dialog.js`, `provider-dialog.js`, old addresses in `OldAddressesController`.
- Check: the original code (port 5403, `tools/run.sh twin`) and the conversion (5401) read the same database. Dashboard, room 4 and room 6 at 375, 768 and 1440 px: 0 pixels differ. Tool: `tools/twin.py`.
- Click test (`tools/vote_flow.py`): vote, seal, last vote, restart, lock with a wrong and a right date, 403/404, antiforgery: all as expected.
- Offline tests: 485 passed, 0 failed, 3 skipped (same as the original).
- Intentional tiny difference: the session tab said "Room for all undefined people" in the original; it now shows the real number.

## Checkpoint: rooms, messages and final plan (24 Dec 2026)

- Converted: `/Rooms`, `/Rooms/Details/{id}`, `/Rooms/Join?code=`, `/Rooms/Invite/{id}`, the meeting dialog, `/Messages`, the bell, `/FinalPlan/Index/{id}` with reserve, withdraw, guides, RSVP, brief, calendar and complete.
- Reservations are safer: the form sends only the note and the language. The date, time and group size are read from the locked plan on the server.
- One test expected the old bell address (`recommendations.html`); it now requires the exact new address.
- Deleted scripts without a caller: `compromise-panel.js`, `event-rsvp.js`, `group-text.js`, `room-actions.js`, `recommendations.js`.

Intentional differences: the invite link is `/Rooms/Join?code=…` (old links still work); a message address shows `?request=`; the few "couldn't load" boxes are the normal error page; copying a link without clipboard permission shows a prompt.

## Checkpoint: Create and Preferences (24 Dec 2026)

- `/Rooms/Create`: two ordinary forms (plan, event). `create.js` only shows one step at a time, updates the ticket and keeps a draft in the browser tab.
- `/Preferences/Index/{id}?step=1..6`: one form. Every step change is a POST that saves the draft and redirects to the next step (Post-Redirect-Get). `preferences.js` only moves the calendar, sliders, choices and map.
- Compared the original and the conversion side by side: the same clicks save the same row, days and choices.
- Offline tests: 485 passed, 0 failed, 3 skipped.
- Deleted scripts without a caller: `describe-search.js`, `plan-waiting.js`.

Intentional differences: going back one step also saves the draft (the original kept it in the tab until the next step forward); after "Back" in the browser the step is read from the server again.

## Checkpoint: first integration (24 Dec 2026)

- Session B's pages are merged. The place cards of the homepage and "New to town" are drawn by Razor (`DiscoveryService`, `_PlaceCards`): the same 42 cards in the same order, same filters.
- Every old address answers 301. The navbar, footer and error pages use real links.
- Offline tests: 488 passed, 0 failed, 3 skipped (three new address cases).
- Documents: `api.md` became `addresses.md`; `architecture.md` and `backend-explained.md` describe the MVC flow.

## Checkpoint: admin area merged, no API controller left (24 Dec 2026)

- Deleted without a caller: `providers-store.js`, `page-art.js`, `page-helpers.js`, `Controllers/Api/`.
- Offline tests: 488 passed, 0 failed, 3 skipped.
- Next: the last JSON action (`/Workspace/Draft`), the 15 business cycles against the original, roles, animations, the converted demo.

## Checkpoint: no internal JSON left (24 Dec 2026)

- `/Workspace/Draft` is a form that answers the partial view `_Draft`. `api.js` is gone; `nav-avatar.js` keeps the picture in the top bar.
- There is no exception to list: no action of Gather reads or answers JSON any more. Outside services (Groq, SMTP, Jitsi) are unchanged.
- Offline tests: 488 passed, 0 failed, 3 skipped.

## Comparison with the original (25 Dec 2026)

Two copies started from identical databases. The AI was off; saved recommendations were used.
The tests are outside the repository, in `%USERPROFILE%\GatherMvc\compare` and `...\tools`.

| What | Result |
|---|---|
| 15 business cycles, 212 steps (`outcome.py`) | Same saved rows, same letters, same messages. Left: addresses and the differences below |
| Who may open what (`access.py pages`), 1,090 checks | Same page and status; partner and workspace pages have a more exact address |
| Forms sent by people who may not use them (`access.py actions`, `dialogs.py`), 416 requests and 55 dialog forms | None changed a row it should not |
| Votes, budgets, wishes and hidden scores of others (`access.py private`) | Never sent to another person |
| Pictures at 375, 768 and 1440 px (`twin.py`, `scroll_pair.py`) | 0 pixels on most pages; on the others only address text, up to 8 pixels, or shifts of 0-1 px |
| Movements (`motion.py`), 68 scenes | Same, except the ones listed below |
| Offline tests | 488 passed, 0 failed, 3 skipped (they need special set-up) |

Found by this comparison and fixed: an empty note was saved as NULL instead of an empty text; the people to tag stood in another order;
the meeting form showed its error to outsiders before the manager check; the old calendar address was missing;
cards slid in on pages where the original shows them at once; colours faded when a step of Create opened.

### Differences that stay

Addresses and pages:
- Searches of the admin area, the message (`?request=`) and the invite code (`/Rooms/Join?code=`) are in the address. After sending preferences the address has no `?step=6`.
- "Couldn't load" boxes are the normal error page. Some refusals are a short general message. The session tab shows the real number of people.
- The homepage link "Features" scrolls to the section. The original scrolled and then also loaded the page again.
- The admin count "Live on Gather" is right immediately after a suspension; the original showed the old number until a reload.
- "Open directions" is a link. Copying without clipboard permission opens a prompt. Profile fields save one after the other.
- Preferences: "Back" also saves the draft.

Movements:
- In the original the cards of Invite (about 1 visit in 3), Voting and Final plan (now and then) slid in when the browser was a little late. They are now always in place at once.
- Dashboard: the original drew the "Coming up" card visible, hid it and revealed it again. It is now only revealed.
- The partner workspace no longer shows the landing page for a moment while it loads.
- Create: the chosen type colours for a quarter of a second behind the opening strips. Gallery: the frame around an opened photo fades in.

### Not covered

- No live AI call was made. The AI code itself was not changed; its answers were tested with made-up ones.
- No real email was sent and no real Jitsi call was joined.
- The LocalDB tests were not run, because LocalDB belongs to Visual Studio.
- Only Chromium was used, not a real phone, Firefox or Safari.

### Converted demo

`%USERPROFILE%\GatherMvc\demo`, database `GatherMvcDemo`, address `http://localhost:5410`. `restore-demo.ps1` prepares it, `start-demo.ps1` starts it.
It has its own database and files; the presentation demo on port 5300 is not touched.
