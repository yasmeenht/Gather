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
- 354 tests pass and 1 live AI test is skipped by default.
- The demo seeder tests run alone, which fixes an intermittent failure (`86994df`).
- `--seed-demo` runs only in Development, then exits.

## What I learned
> TODO (Yasmeen): your own notes per group above.
