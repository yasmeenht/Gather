# Improvement plan: tracker and handover

Base: `submission/final` at 71612fe. Work: branch `claude/project-thread-16hg5y`, folder `GatherRepo\improvements`.
Checked version: folder `GatherRepo\latest`, tag `gather-verified`, <http://localhost:5330>, `start-gather.ps1`.
The owner opens `GatherRepo\latest\Masterpiece-MVC.sln` and presses F5: same folder, commit, port and database (`GatherLatest`). Before a build,
Visual Studio stops a copy that already runs from that folder (`tools/free-port.ps1`). After every verified fix: move the tag, then run `start-gather.ps1`,
which also updates the database. F5 alone does not update the database or the commit.

## Rules that stay in force

- Never change `main`, `submission/final`, their folders, the older databases or the demo on port 5300.
- A batch is done when the build, unit tests, LocalDB tests, migration (empty and with older data) and browser checks pass. Only then move the tag.
- Votes, wishes and members' budgets are private. Partners never see them. A quotation is never called revenue. No invented numbers.
- C# decides who is eligible, the score and the order. AI only reads text.
- Pass the connection string explicitly to every tool: the user secrets still point to the older database.

## Run and test

| What | How |
|---|---|
| Unit tests | `dotnet test MasterpieceMVC.Tests --filter "FullyQualifiedName!~LocalDb"` |
| Tests with real locks | set `GATHER_TEST_LOCALDB_INSTANCE=GatherImprovements`, then `--filter "FullyQualifiedName~LocalDb"` |
| Development copy | port 5331, database `GatherImprovements` on `(localdb)\GatherImprovements` |

## Agreed decisions

1. A session with bookings keeps its date and time. The partner cancels it and may name a replacement.
2. Planning again creates a linked new Gather. The old plan stays as it was.
3. The second AI adjustment of the weights is removed.
4. Scoring version 2: 70 % average, 30 % least satisfied member. The old version stays as a setting until the final review, then goes.
5. The manager may choose self-guided places when no tour fits. Every member is told.
6. Only the customer confirms an event. Stock is taken only then.
7. Six main sidebar items, with notifications in the header.
8. Business rules use the defaults from the technical review (capacity, tours, expiry, events).

Rules added in the final assessment: an unknown diet or accessibility fact is shown as "to be confirmed", never as a match; Gather never
calls a place allergy-safe; explanations describe the option, not a member; at most five open studios, chosen by the customer.

## Batches

| Batch | Content | State |
|---|---|---|
| 0 | Setup, tracker, baseline: 488 unit tests, 23 LocalDB tests (1 outdated test repaired) | done |
| 1 | Request history, correct statuses | done |
| 2 | Session cancel and move, guide experience, skipped answers, closing time | done |
| 3 | Portal design, sidebar, Overview | done |
| 4 | Search, filters, calendar, pause, blocked dates, notifications, expiry, view tracking | done |
| 5 | Confirmed wishes, attributes, scoring version 2 | done |
| 6 | Activity information, walk-ins, planning again | done |
| 7 | Restaurant capacity and offers | done |
| 8 | Private tours, then fixed departures | done |
| 9 | Event Studio, then live updates | done |
| 10 | Insights | done |
| 11 | Security header, styles, documentation, partner guides | done |
| 12 | GitHub build and tests, whole-application tests, health checks, logs, accessibility, privacy review. Public deployment is excluded by the owner | done |

## Issues

| # | Issue | Batch | State |
|---|---|---|---|
| 1 | Session cancelled without telling the group | 2 | fixed |
| 2 | Booked session moved silently | 2 | fixed |
| 3 | Restaurant offers invisible to guests | 7 | done |
| 4 | Restaurant overbooking | 7 | done |
| 5 | Invented guide experience (5 years) | 2 | fixed |
| 6 | Skipped intensity becomes "Chill" | 2 | fixed |
| 7 | Closing time after midnight not checked | 2 | fixed |
| 8 | Cancel, withdraw and decline mixed | 1 | fixed |
| 9 | No request history | 1 | fixed |
| 10 | No walk-in management | 6 | fixed |
| 11 | No search, filters, sorting or pages for requests | 4 | fixed |
| 12 | Requests never expire | 4 | fixed |
| 13 | `HubService` loads everything for each tab | 3, 4 | parts per page since batch 3 |
| 14 | Public directory loads everything | 11 | fixed: each page asks only for the partners it shows |
| 15 | `partner_daily_stats` unused | 4, 10 | fixed: views counted since batch 4, shown in Insights |
| 16 | Points for dates and hours have no effect | 5 | fixed |
| 17 | Wishes change weight, not content | 5 | fixed |
| 18 | One matching tag gives full interest points | 5 | fixed |
| 19 | Raw wish read twice by AI | 5 | fixed |
| 20 | H5: wishes partly understood | 5 | fixed |
| 21 | H7: unnecessary matching retry | 5 | fixed |
| 22 | Free-text activity categories | 5, 6 | fixed: free text for people, the word list for matching |
| 23 | Walking level ignored | 8 | fixed: a tour states it, or its places do |
| 24 | `WantsGuide` has no effect | 8 | fixed: a setting of the Gather, no longer a question for each member |
| 25 | Guide fee added after voting | 8 | fixed: the full price is known before voting |
| 26 | Generic destination tags, assumed durations, no opening hours | 5, 8 | fixed: hours are entered by an administrator or shown as "not stated" |
| 27 | Shared partner lock allows two confirmations over capacity | 7 | fixed |
| 28 | Event guest limit of 100, no event time | 9 | fixed: 1,000 guests, a start time, organisers state their own largest event |
| 29 | No Content-Security-Policy | 11 | fixed for scripts and frames; inline styles stay allowed |
| 30 | CSS duplication, colours, breakpoints | 3, 11 | fixed: one design system, nine copies removed |
| 31 | External font requests | 11 | fixed: the fonts are files of Gather |
| 32 | Outdated documentation, no partner guides | 11 | fixed; the Word and PowerPoint files still describe the submitted version |
| 33 | LocalDB tests not run since the MVC conversion | 0 | fixed |
| 34 | AI quotas and caches in memory | | kept: right for one server |
| 35 | `promotions` table unused | 11 | kept and documented |
| 36 | One account per partner | | postponed |
| 37 | A confirmed reservation could not be cancelled with a reason | 1 | fixed |

The final QA round of 28 December (24 reported defects, 14 new ones) has its own record: [reports/final-qa-2026-12-28.md](reports/final-qa-2026-12-28.md).

## Handover notes

- Batch 1: change a request only with `PartnerRequest.MoveTo` (status and history together). `RequestStatus` holds the names and lists. The
  migration `RequestHistory` corrects old "declined" rows only where a notice or a released booking proves the cause.
- Batch 2: `SessionService` owns all session changes. A used session is never reopened, moved or deleted, only cancelled. Cancelling ends the live
  requests, frees the seats and tells every member of the groups that asked for it or planned it. `CancelledPlanAsync` gives the warning on the
  final plan and room page; batch 6 adds the "plan again" button there. A skipped answer is stored as no answer.
- Batch 3: every portal page uses `_PortalLayout` (sidebar, tabs, sheet; styles in `workspace/portal.css`). `PortalService.Sections` is the only list of
  pages. The Overview has its own queries. `WorkspaceParts` says what a tab loads; reading a part that was not loaded throws. Calendar joins the
  sidebar in batch 4 and Insights in batch 10, when they have something to show.
- Batch 4: `RequestExpiry` holds the one rule for "over" (in code and as a query). Pages use it at once; the worker writes it down every ten minutes.
  `RequestListService` builds the list and the page of one request, `PartnerCalendarService` the calendar. A blocked day (`partner_closed_days`) and the
  pause (`accept_groups`) are checked in matching, at the lock, when a request is sent and when it is confirmed. Confirmed bookings always stay.
  `ViewCounter` saves only numbers per day: once per visitor, never the owner or an administrator.
- Batch 5: `WishCatalogue` is the only list of words that can be compared; each one needs a system tag (a test checks it). The AI reads a text before the
  member submits (`WishService`), rows with `from_text` are its proposals. `GroupScorer` is version 2, `RuleScorer` + `RoomMaxima` version 1; delete version 1,
  `MatchingOptions` and `MemberWants.Focus/Interests` after the final review. `attributes.json` holds what each example place states.
- Batch 6: `WishCatalogue.ActivityWords` joins the words of an activity and its business: for each group of words the activity wins if it says anything.
  `rooms.youngest_age` (optional, manager, before the top 3) leaves out activities with a higher minimum age. `SessionService` also edits and cancels
  bookings written by hand; the seats of a Gather group change only through its request. `ReplanService` shows the warning on a locked plan (session
  cancelled, booking cancelled or refused) and starts one new Gather per old one (`rooms.replaces_room_id`, unique). Answers become drafts.
- Batch 7: `SeatPlan` is the one rule for restaurant seats: the seats given to Gather (`gather_seats`, special times in `partner_seat_windows`) minus the
  confirmed groups that sit there at the same moment. Matching, the lock and sending look at it; confirming counts again while it holds an update lock on
  the partner row. `RestaurantPrice` is the one rule for the price: average dish, less the best whole-bill offer that applies, plus the fee. Offers from before
  this batch count only after the partner has saved their conditions (`terms_checked`). A request keeps its discount, price and visit length.
- Batch 8: a trip now recommends a tour (`tour_packages`, a kind of listing) and not a destination. `TourFacts` is the one description and price of a tour,
  `GuideDiary` the one rule for the guide's time, `TourMatcher` the one check, used in matching, at the lock, when a request is sent and when it is confirmed
  (then under the lock of the partner row). `TourService` owns the changes: the route, the length and the kind of booking stay while a group uses the tour.
  Fixed dates (`tour_departures`) work like activity sessions, and `GroupNews` tells the groups of both. No fitting tour: `GuideChoiceService` lets the manager
  continue without a guide (saved in `rooms.self_guided_by` and `self_guided_at`). `guide_places` stays for old requests only. Example tours: `tours.json`.
- Batch 9: an event is agreed between the customer and one organiser. `StudioService` owns every step, `StudioBasket` is the one rule for prices and stock,
  `StudioViewService` builds the page for both sides, `EventBriefService` asks organisers. Lock order: event, organiser, then requests by id; two events with one
  organiser deadlocked before that. `StudioSignal` only says "changed". The migration `AddEventStudio` turns older offers into studios with the same versions.
  Item drawings live in `EventArt`, their styles in `assets/event-items.css`. `EventOfferService` and the old offer page are gone.
- The start script gives the example partners (`@gather.demo`) the example password of that computer (`--open-demo-partners`, Development only), and lists them in
  `docs/test-accounts.md`, which Git ignores.
- Batch 10: `InsightsService` reads, `InsightMath` calculates; the meaning of each number is in [insights.md](insights.md). No new table was needed: the request history,
  the saved options, the sessions, the studios and `partner_daily_stats` hold everything.
- Batch 11: `SecurityHeaders` sets the header; the call server comes from `Jitsi:Origin`. Never put a script or an `onclick` in a view. `gather.css` replaced nine
  copies of the same rules; each page's computed styles were compared with the old look. `ProviderCatalog` and `ProviderQueryService` read by id or by kind.
- At the final merge: change the branch in the README clone command, and remove scoring version 1 (batch 5) after the owner has seen the comparison.
- Final regression: [reports/final-regression.md](reports/final-regression.md).
- Batch 12: `GatherWebApp` starts the whole application with its own temporary database, without AI, email or workers. The new tests found that two actions shared
  `/Workspace/ReadNotice` (since batch 4), so a partner could not open a notification; the banner uses `DismissNotice` now. `PhotoPrivacy` cleans every uploaded photo.
  `dialog-focus.js` holds the focus in a dialog (the older `confirm-dialog.js` and `provider-dialog.js` do it themselves). The test package `Microsoft.AspNetCore.Mvc.Testing` was added to the test project only.
- Waiting for the owner: approval of the new scoring after manual testing (then version 1 goes), the merge, the decisions in [privacy.md](privacy.md), public deployment.
- Found by the owner on 26 Dec: the buttons of the partner page ended on the member sign-in. Their decision: applicants never leave the wizard. `Partners/Choose` and
  `Partners/Apply` are open to visitors; step 1 makes the account, confirms the email or logs in (`PartnerAccountController`, `apply-account.js`) with the rules and limits of the
  normal pages. Sending an application and opening its documents still need a signed-in account with a confirmed email, checked on the server.
- Requested by the owner on 26 Dec: a year of invented history (`DemoHistory`, `--seed-history`). It writes normal rows by the rules of the services (one status chain for
  each request, seats, one tour a day, version totals), so every number in the portal is counted, not typed in. It joins the example accounts a year earlier and fills empty
  Gather seats; nothing else that exists is changed. `DemoHistoryLocalDbTests` checks the rules.
