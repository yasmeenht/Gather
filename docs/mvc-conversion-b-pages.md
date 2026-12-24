# Session B: converted pages

Rules and address map: `CONVERSION-RULES.md` next to the repository. This file lists what session B changed.

| Page | State | Checked |
|---|---|---|
| Account: Login, Register, Verify, Forgot, Reset | converted | server HTML equal to the original on all five pages (links aside); offline tests |
| Home: Index, How, Features, Town, Classic | converted (live place cards stay with session A) | server HTML equal to the original |
| Pricing | converted | server HTML equal to the original |
| Memories: Archive, Gallery (studio, large view, upload, tags, report, recap) | converted | visual comparison at 375, 768, 1440 px: equal, except the archive links (room id instead of album id, as in the address map); every action clicked in a browser |
| Profile (photos, photos of you, settings, saved places, edit, picture, share, pin) | converted | equal at 375, 768, 1440 px for three accounts; tabs and dialogs compared too; every action clicked, also refused input |

## Old addresses that need a 301 (shared file, session A)

`/pages/home/home.html`, `/index.html` → `/` · `/pages/home/classic.html` → `/Home/Classic` · `how`, `features`, `town` → `/Home/…` ·
`/pages/subscription/subscription.html` → `/Pricing` · `/pages/{login,register,verify,forgot,reset}/….html` → `/Account/…`.
The query must be kept (`returnUrl`, `next`, `email`, `token`).

Gallery: `?archive=a-ROOM` and `?room=ROOM` → `/Memories/Gallery/ROOM`; `?archive=ALBUM` and `?id=ALBUM` → `/Memories/Gallery?album=ALBUM`. Archive → `/Memories/Archive`. Profile → `/Profile`.

## Wanted in shared files (session A)

- `Program.cs`: `LoginPath = "/Account/Login"`.
- `_PublicNavbar`, `_PublicFooter`, `Error/NotFound`, `Rooms/Unavailable`: real links instead of `#/login`, `#/town` … ; then `connectPageLinks` in `public.js` can go.

## Removed APIs

- `GET api/albums/{id}`, photo upload, edit, delete, tags, like, order, style and report: forms of `MemoriesController`.
- `GET api/ai/albums/{id}/recap`: `/Memories/Recap/{album}` answers a small partial view, loaded after the page because the AI may be slow.
- `api/me/*` (all) and `api/albums`: forms and dialogs of `ProfileController`. `MeApiController` and `MemoriesApiController` are gone.
- One text differs: the "Pin a Gather" dialog said "0 photos" for every Gather; it now shows the real number.
