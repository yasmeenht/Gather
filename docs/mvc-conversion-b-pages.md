# Session B: converted pages

Rules and address map: `CONVERSION-RULES.md` next to the repository. This file lists what session B changed.

| Page | State | Checked |
|---|---|---|
| Account: Login, Register, Verify, Forgot, Reset | converted | server HTML equal to the original on all five pages (links aside); offline tests |
| Home: Index, How, Features, Town, Classic | converted (live place cards stay with session A) | server HTML equal to the original |
| Pricing | converted | server HTML equal to the original |

## Old addresses that need a 301 (shared file, session A)

`/pages/home/home.html`, `/index.html` → `/` · `/pages/home/classic.html` → `/Home/Classic` · `how`, `features`, `town` → `/Home/…` ·
`/pages/subscription/subscription.html` → `/Pricing` · `/pages/{login,register,verify,forgot,reset}/….html` → `/Account/…`.
The query must be kept (`returnUrl`, `next`, `email`, `token`).

## Wanted in shared files (session A)

- `Program.cs`: `LoginPath = "/Account/Login"`.
- `_PublicNavbar`, `_PublicFooter`, `Error/NotFound`, `Rooms/Unavailable`: real links instead of `#/login`, `#/town` … ; then `connectPageLinks` in `public.js` can go.

## Removed APIs

None yet.
