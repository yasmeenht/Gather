# Change log: finish/day-v2

The branch's work since `main`, grouped by feature. "How tested":
- **Automated** means xUnit, a build, or a JavaScript parse check.
- **Static browser check** means a static copy of the page in the browser with sample data; the running app was not used.
- **Manual** means you tested it in the running app.

Nothing below is marked Verified until it is manually tested. Status lives in `docs/Gather-Master-Plan-V2.html`.

## Planning flow and room rules
- **One next action everywhere** (Dashboard, Rooms, room page share `room-actions.js`).
  *Why:* the dashboard disagreed with the Rooms page. *Files:* `assets/room-actions.js`, dashboard, rooms. *How tested:* automated + earlier manual.
- **Pending invitations gate matching (D1), the manager finds the top 3 once (D9), Continue without pending invitees.**
  *Why:* a shortlist must not change under people. *Files:* `Services/Rooms`, `Services/Matching`, `assets/plan-waiting.js`. *How tested:* automated (D1/D9 tests).
- **Anonymous voting (D6, G-09).** Only participation and final totals; never who chose what. *Files:* `VotingService`, `pages/vote`. *How tested:* automated.
- **Activity sessions only on days everyone is free; the matched day is shown (X03, C06).** *How tested:* automated.
- **Preferences locked after submission; the page stops sending details and limits (D9, Q6).** *How tested:* automated.

## AI features ("AI proposes, C# decides")
All of them use C# facts, checked JSON or placeholders, an hourly limit and a template fallback. No private data is sent.

| Task | Feature | Files | How tested |
|---|---|---|---|
| C05 | No member notes to the AI, unsafe reasons replaced | `Services/Ai/AiRanker.cs`, `AiResponseValidator.cs` | automated |
| C06 | "Why these options" panel | `pages/recommendations` | automated |
| C07 | Plan in a sentence (create page) | `PlanSentenceReader.cs` | automated |
| C09 | Compromise assistant | `ConflictFinder.cs`, `CompromiseService.cs` | automated |
| C10 | Final-plan brief, share text, calendar file | `PlanBriefService.cs`, `pages/final` | automated |
| Q1 | Wish preview chips | `WishReader.cs`, `pages/preferences` | automated |
| Q2 | Tie comparison in words | `pages/vote` | automated |
| Q3 | Memory recap | `MemoryRecapWriter.cs`, `pages/gallery` | automated |
| Q4 | Fairness meter (manager) | `FairnessCalculator.cs` | automated |
| Q8 | Partner listing draft | `ListingDraftWriter.cs` | automated |
| Q9 | Admin report triage | `Services/Admin/ReportTriage.cs` | automated |
| Q10 | Describe-it search: **deferred**, endpoint answers 404 | `DescribeSearch.cs` | automated (service only) |
| X10 | Labelled wish set and harness (live test opt-in) | `MasterpieceMVC.Tests/TestData` | automated |
| X15 | Admin AI health card | `AiHealthService.cs` | automated |

## Security (Codex X02–X08 and fixes)
- Admin bootstrap can't promote existing accounts (G-01). Verified active accounts are required across sign-in and recovery.
- Room and join-link data is limited to the viewer's access (X04). Admins never take part in rooms.
- Partner photos are stored privately and read through an authorizing controller (G-06). Audit partners are excluded from public directories (X08).
- Maintenance mode and enforced admin settings (X06). TLS SMTP for production, file mail in Development (X05).
- Patched Identity and EF Core packages (G-15). Escaped avatar URLs and CSS `url()` values (G-13/X09).
- *How tested:* automated; see `docs/Gather-Security-Audit.md`.

## Interface (checkpoint 8)
| Task | Change | How tested |
|---|---|---|
| D7 | Homepage and old prototype copy: "Free for groups · partners pay" | static browser check |
| Q5 | Skip the story button (phones: appears once the story starts), hint no longer covers the note, `#how`/`#features` land on the section | static browser check at 1440 and 375 |
| Q12 | Voter chips with initials and the full name, "Hidden until everyone votes", 2 options centred | parse check |
| Q13 | Profile counts lead with Gathers and people you plan with, Photos tab | parse check |
| X09 | Profile tabs scroll at 375, no empty quote marks | parse check |
| X12 | Readable dates and times, "1 person", New marker on notifications, inbox stacks on phones | parse check |
| C12 | Dashboard "do this now" hero, shared state kit (loading, error, waiting, empty) on Dashboard, Combine, Top 3, Archive and Messages; greeting follows the clock; one start button on an empty dashboard | static browser check (dashboard, 1440 and 375) |
| — | Labels on icon-only Close and Copy-link buttons | parse check |

## Earlier interface work
- Bottom tab bar on phones, and the active state fixed.
- The prototype "All screens" dock removed. The Admin footer link removed from public pages.
- 404 message readable, with Open dashboard only when signed in.
- 32 px slider handles.
- Room titles no longer underlined.

## Tests and tooling
- At that point 354 tests passed (latest count: see [testing.md](testing.md)).
- The demo seeder tests run alone, which fixes an intermittent failure (`86994df`).
- `--seed-demo` runs only in Development, then exits.

## What I learned
> TODO (Yasmeen): your own notes per group above.

## Batch 13 (22 Dec 2026)

| Task | Change | Commit | How tested |
|---|---|---|---|
| — | Merged Codex through 85a21f4: SQL-side city, price and visit checks; bounded AI attempts; wish accuracy metrics; timeout and backup recovery | f6320a9 | automated (418 → 419 tests) |
| Event plans | Share message and all-day calendar file from the accepted organiser offer (no invented time or per-person price) | df61c47 | automated + browser (events journey 34/34) |
| Event city | Event rooms choose their city (required, no Amman default) | 3f7575f | browser |
| Guides | Optional public or business name; the approval notice uses it | 3f7575f | browser (guide journey 38/38) |
| X15 | AI health: backup-model use, replaced reasons, current setup (no key or model names) | fd745f9 | automated |
| X07 | Admin: labels from 900 px, distinct Partners icon, filters on one row, readable application answers, "Photo unavailable", table scroll hints | 32dbe67 | browser |
| Q12 | Partner workspace: unread notices share one banner | 89de0ab | browser |
| Q13 | Profile: "Pin a Gather", "Photos of you", compact empty photo strip | f518d31 | browser |
| C08 | Phones: signed-in home bar and profile tabs fit 375 px | 94c2c7f | browser sweep, 12 pages × 3 widths, 43/43 |
| C16 | Fresh install on an empty, separate database | (docs) | automated browser run |
| X18 | README: SMTP, AI limits, docs index; backend explainer; AI benchmark | (docs) | reviewed |

Browser checks are automated (Playwright) on separate databases, not Yasmeen's manual testing.

## Batch 14 (22 Dec 2026, branch `claude/batch14`, not merged yet)

| Task | Change | Commit | How tested |
|---|---|---|---|
| C15, X16 | Unreachable prototype code removed from ten page scripts and the admin script | b0481b8 | 48 page snapshots compared, browser |
| C15 | Fonts, shared page styles and icons kept once instead of copied into each page | eacaabf | 48 page snapshots compared, browser |
| C14, X16 | Event rooms fill the page, no empty chips, honest map, headings and names for screen readers, hidden hub demo screens removed | 75962c1 | browser, 141 page views |
| C14 | Final plan names the guide; real photo counts; soonest plan first; no invented room name; rejected-partner wording; admin icon | fc05762 | browser |
| C14 | AI percentages show "%" | 3a3b128 | browser |
| C11, C13, C17, X18 | Documentation index and guides, regression report, review of Codex's work, final-review preparation. AI documents corrected: in AI rankings the points are the AI's and the reasons are C#'s | (docs) | checked against the code |

## Batch 15 (22 Dec 2026, branch `claude/batch15`)

| Task | Change | Commit | How tested |
|---|---|---|---|
| — | Merged Codex through 617bdc5: AI diagnostics, safer wish text, more Arabic wishes, plan cache fixes | 036b93a | 435 unit tests, full browser regression |
| X15 | AI health separates live answers, saved rankings and accuracy | 99ae34c | browser with real AI calls, 3 widths |
| C06 | "Why these" says who gave the points; no technical notes for members | c52bdf1 | browser |
| C14 | Lock form starts from the saved day and time that fit everyone | cbe12da | browser, tie and restaurant cycles |
| C14 | Finished partner setup opens the preview, where Publish is | 0ecac24 | browser, new-listing cycle |
| C13, C17, X18, X19 | Regression 2, status of every planned task, three environments, updated AI and architecture guides | (docs) | checked against the code |
| — | Merged Codex 98ffffc: C# scores and orders every eligible place; the AI may only adjust six group maximums by up to 5 | e3a3ea6 | 416 unit tests, ranking checks, full browser regression |
| C06 | Badges and "Why these" for the new method, older results keep their wording; one- and two-option rooms explained | cec7949 | browser, 5 older rooms, 3 widths |
| X15 | AI health wording for the new method | 2e0cba8 | browser with real AI |
| C13, C17, X18, X19 | Regression 3, scoring guide and interactive scoring page rewritten | (docs) | interactive page run through every preset |

## Batch 16 (22 Dec 2026, branch `claude/batch15`, needs Codex's `49fe089`)

| Task | Change | Commit | How tested |
|---|---|---|---|
| Q5, C15 | Seven unused files deleted | 17f06dd | browser |
| X16 | Partner page without sample data, fake buttons or a fixed date | 17e60ff | browser |
| C14, C15 | Shared page helpers; people's names and text can no longer run as code | 16abd05 | injection test on 47 pages |
| C06, C08, C10, C13, Q9 | Screens for strict budgets, prices and fees, starting point, organiser cities, unavailable options and restarting a vote | a0042a3 | browser, trial merge with `49fe089` |
| C14 | A cross for reasons against a place; readable buttons | ad6d8fe | browser |
| C06, C14 | One- and two-option rooms show distance and unavailable notices | bd6fa96 | browser |
| C13, C17, X18, X19 | Regression 4, integration steps, updated statuses | (docs) | checked against the code |

## Batch 17 (22 Dec 2026, branch `claude/batch15`)

| Task | Change | Commit | How tested |
|---|---|---|---|
| — | Merged Codex `49fe089`: strict budgets with fees, distance, organiser cities, unavailable options, photo privacy, email limit | 23d3514 | 427 unit tests, full browser regression |
| C14, X06 | Admin pages say when loading failed; settings can no longer be saved from default values | 3238d70 | browser, all admin pages with failing API |
| C14 | A finished vote keeps its result when only a losing option is unavailable | 3238d70 | browser |
| C14 | The starting point is rounded to about 1 km | 3238d70 | browser |
| C12, X07 | Gallery photos open with the keyboard; profile link has a name; darker grey admin text | 3238d70 | browser, 94 views |
| C11, C13, C16, C17, X18, X19 | Review of Codex's Batch 16, regression 5, second fresh install, manual checklist, demo update, scoring and database guides corrected | (docs) | checked against the code |

## Batch 18 (22 Dec 2026, branch `claude/batch15`)

| Task | Change | Commit | How tested |
|---|---|---|---|
| — | Merged Codex `14684a9`: reservations only at the locked time, approved email limits, safer vote recovery, Arabic wishes | c954e64 | 432 unit tests, full browser regression |
| C14, Q11 | Fixed date and time on reservations, explained old votes and limits, neutral verification page | b47269d | browser, 3 widths |
| C12 | Coral, green and purple labels and other pale text darkened | b47269d, 6071720 | browser, 94 views |
| C12 | How and Features have a main heading for screen readers | aa824be | browser, 47 pages |
| C14 | One wording for loading errors, always with "Try again" | 6071720 | browser, all pages with failing API |
| X11 | Partner settings that never worked removed from the page | 6071720 | browser, partner cycles |
| C11, C13, X18, X19, M03 | Review, regression 6, README setup help, old documents in `history/`, updated demo copy, tracker and checklist | (docs) | links checked; demo run twice |

## Final batch (23 Dec 2026, branch `claude/batch15`)

| Task | Change | Commit | How tested |
|---|---|---|---|
| — | Merged Codex `20c50ab`: private scores and budgets, area names, trip regions, price check at reservation, ready notice, sign-up message | 5f3b87f | 450 unit tests, full browser regression |
| C06, Q4 | Planning pages compare facts instead of scores; budgets and distances are never shown | 3ed53d8 | browser, 7 rooms, 3 widths |
| X16, X11 | Partner page split into 22 files, small admin script instead of the prototype, real partner records | 52b1621 | browser, every partner tab and admin page |
| X16, C15 | Sample providers, browser-only saves and unused styles removed | 844b3cb | browser, 58 pictures compared before and after |
| C16 | The demo-place file is back for the import command | 7a255c4 | fresh installation |
| C14 | The dashboard no longer says "Loading" forever after an error | after 7a255c4 | browser |
| M03 | Final demo: own folder, scripts, backup, restore, movable dates | tools/demo | demo run after a restore |
| C11, C13, C17, X18, X19 | Final handoff, regression 7, all guides, tracker, checklist, report | (docs) | links checked |

## Final integration (23 Dec 2026, branch `claude/batch15`)

| Task | Change | Commit | How tested |
|---|---|---|---|
| — | Merged Codex `7f4b356`: withdrawing, decline reasons, saved explanations, sign-up notices, `Middleware/` and `Data/Seeding/` | 064a774 | browser |
| BC09, C06 | Withdraw button, reason when declining, saved explanations on the cards | c69e00f | browser, 3 widths, simultaneous clicks |
| — | Merged Codex `fbc1956`: password only with email proof, private group answers, admin control of partners, demo data out of the public folder | 6cf0375 | 461 unit tests, full browser regression |
| X11, X07 | Admin partner directory: every partner, suspend, restore, hide a listing | 153d8bc | browser |
| X05 | Password field on the code page; withdrawn and declined named separately; owners see why a dish or service is hidden | after 6cf0375 | browser |
| X18 | API overview; all guides brought to the final behaviour | (docs) | checked against the code |
| X06, X17, Q11 | Merged Codex `0a07420`: Jitsi calls (off until a protected host is set), weekly digest (off), restoring hidden listings, name on the code page | 3cd14f7 | 470 unit tests, browser |
| — | Merged `claude/batch15` into `finish/day-v2` | 468cc9c | 470 unit tests, 1,074 browser checks |
| X10 | Accuracy measured with the real AI: held out 92% precision, 88.5% recall | f131924 | live |
| B48, B49 | A dish hidden by its owner is not called "Hidden by Gather"; uploads are never published with the program | f131924 and later | browser |
| B50 | Older private photos cannot be opened through odd addresses; development database migrated | `PublicFiles.cs` | 15 unit tests, real data |
| X06 | On a phone the bottom menu covered the lower part of a call (B47) | after 3cd14f7 | browser |
