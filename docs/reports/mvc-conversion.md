# Conversion to traditional MVC

24 and 25 December 2026. The pages used to call an internal JSON API from JavaScript. Now controllers fill typed ViewModels, Razor draws the
pages and forms make the changes. The design, the rules and the database stayed the same.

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

## Internal APIs

Removed: `RoomsApiController`, `AiApiController`, `ConversationsApiController`, `EventOffersApiController`, `NotificationsApiController`,
`HubApiController`, `MeApiController`, `MemoriesApiController`, `PartnerApplicationsController`, `SubscriptionsController`.
Also removed: `ProvidersApiController` and all `/admin/api/...` addresses. `Controllers/Api/` no longer exists.

Some service rules had an API address but no button in the original either: remove a joined member, replace the invite code, edit a room.
Their addresses are gone; the rules and their tests stay in `RoomService`. The "describe-it" search is still switched off, as decided; its service and tests stay.

The tests that called the API controllers now call the real MVC controllers (`PlanningScenario.Page<T>`), or the service when no page has the action.

## Comparison with the original (25 Dec 2026)

Two copies started from identical databases. The AI was off; saved recommendations were used.
The comparison scripts are kept outside the repository because they use test accounts.

| What | Result |
|---|---|
| 15 business cycles, 212 steps | Same saved rows, same letters, same messages. Left: addresses and the differences below |
| Who may open what, 1,090 checks | Same page and status; partner and workspace pages have a more exact address |
| Forms sent by people who may not use them, 416 requests and 55 dialog forms | None changed a row it should not |
| Votes, budgets, wishes and hidden scores of others | Never sent to another person |
| Pictures at 375, 768 and 1440 px | 0 pixels on most pages; on the others only address text, up to 8 pixels, or shifts of 0-1 px |
| Movements, 68 scenes | Same, except the ones listed below |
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
