# Session B: converted pages

Rules and address map: `CONVERSION-RULES.md` next to the repository. This file lists what session B changed.

| Page | State | Checked |
|---|---|---|
| Account: Login, Register, Verify, Forgot, Reset | converted | server HTML equal to the original on all five pages (links aside); offline tests |
| Home: Index, How, Features, Town, Classic | converted (live place cards stay with session A) | server HTML equal to the original |
| Pricing | converted | server HTML equal to the original |
| Memories: Archive, Gallery (studio, large view, upload, tags, report, recap) | converted | visual comparison at 375, 768, 1440 px: equal, except the archive links (room id instead of album id, as in the address map); every action clicked in a browser |
| Profile (photos, photos of you, settings, saved places, edit, picture, share, pin) | converted | equal at 375, 768, 1440 px for three accounts; tabs and dialogs compared too; every action clicked, also refused input |
| Partners: landing, login, application (five steps, documents), status, subscription, organizer profiles and directory | converted | equal at 375, 768, 1440 px, also every step of the application with empty and filled fields for the four partner types |
| Workspace: all tabs, dialogs, preview and setup of the four partner types (`WorkspaceController`, three files) | converted | equal at 375, 768, 1440 px on the same data (edge smoothing of rotated photos aside); every change clicked, also refused input, a suspended partner, items of other partners (404) and a missing form token (400) |
| Admin: dashboard, users, rooms, places, reports, partners (applications, directory, subscriptions), statistics, settings | converted | pages, searches and dialogs equal at 375, 768, 1440 px on the same data; decisions clicked and checked in the database; visitors, members and partners refused (302/403), missing form token 400 |

## Old addresses that need a 301 (shared file, session A)

`/pages/home/home.html`, `/index.html` → `/` · `/pages/home/classic.html` → `/Home/Classic` · `how`, `features`, `town` → `/Home/…` ·
`/pages/subscription/subscription.html` → `/Pricing` · `/pages/{login,register,verify,forgot,reset}/….html` → `/Account/…`.
The query must be kept (`returnUrl`, `next`, `email`, `token`).

Gallery: `?archive=a-ROOM` and `?room=ROOM` → `/Memories/Gallery/ROOM`; `?archive=ALBUM` and `?id=ALBUM` → `/Memories/Gallery?album=ALBUM`. Archive → `/Memories/Archive`. Profile → `/Profile`.

Partners: `/pages/partners/partners.html` → `/Partners` · `login.html` → `/Partners/Login` · `subscription.html` → `/Partners/Subscription`. The query must be kept: `PartnersController.Index` sends `?workspace=true`, `?request=ID`, `?organizer=ID` and `?apply=true` on to the new pages.

Admin: `/pages/admin/<page>/<page>.html` and `/pages/admin/index.html` redirect in the admin `DashboardController` (301, query kept). Nothing to do.

## Wanted in shared files (session A)

- No page loads `assets/page-art.js` and `assets/providers-store.js` any more. With them, `GET api/providers` (`ProvidersApiController`) has no caller left.
- `gather-forms.js`, `toast()`: remove every old toast (`querySelectorAll`), not only the first one.
- `page-dialog.js` sets `overflow: hidden` on the body. That moves a sticky menu when the page is scrolled; `admin.js` undoes it for the admin pages.
- `Program.cs` has two registration lines from session B: `MemoriesPageService` and `ProfilePageService`.

## Removed APIs

- `GET api/albums/{id}`, photo upload, edit, delete, tags, like, order, style and report: forms of `MemoriesController`.
- `GET api/ai/albums/{id}/recap`: `/Memories/Recap/{album}` answers a small partial view, loaded after the page because the AI may be slow.
- `api/me/*` (all) and `api/albums`: forms and dialogs of `ProfileController`. `MeApiController` and `MemoriesApiController` are gone.
- One text differs: the "Pin a Gather" dialog said "0 photos" for every Gather; it now shows the real number.
- `api/hub/*`, `api/partner-applications/*`, `api/partners/{id}/subscription`, `api/providers/event-organizers`: forms and dialogs of `PartnersController` and `WorkspaceController`. The controllers and 24 script files are gone.
- `POST /Workspace/Draft` stays JSON: "Draft with AI" fills two fields and saves nothing.
- `admin/api/*` (users, rooms, places, reports, dashboard, settings, prices, AI health, partners, applications, subscriptions): the controllers of `Areas/Admin`. `partner-documents.js` and the ten old admin scripts are gone.

## Kept as the original does it

- The partner's own preview always says "Ask for price", also when the dish has a price.
- "Start listing setup" on the status page is shown at every step.

## Different on purpose

- Profile fields save one after the other, and other buttons wait for the last save.
- Setup in review mode keeps its step in the address, so a saved form comes back to the same step.
- The admin's old `#admin` part of the partner address is not followed any more.
- Admin searches are in the address, so a reload or a shared link keeps them. A missing reason is reported by the browser at the field, not by a toast.
- The AI suggestion for a report was only tested with a made-up answer, because no live AI calls were allowed.
