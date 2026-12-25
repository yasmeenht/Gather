# Batch 11 report (Claude) · 21 Dec 2026

**Commits on `finish/day-v2`:**
- `a97dd02` merge of Codex through `2f338ac`
- `98e895c` matching
- `07e6bb8` group summary
- this report

**Safety branch:** `backup/finish-day-v2-before-batch11` at `cff52ed`.

Nothing was pushed, and the commits have no co-author trailers. Not committed: the tracker, `appsettings.Development.json`, `.claude/launch.json` and the audit screenshots.

**Evidence kinds:** *Automated* means Playwright (Edge) against an isolated instance on port 5299. **None of this is Yasmeen's personal verification.**

**Test database:** `GatherBatch11Test`, a new and disposable database.
- Visual Studio's LocalDB had stopped, and LocalDB is never started from the shell, so this database was created on the machine's running SQL Server service (`localhost`).
- No other database on that server was read or changed.
- The development database and Rooms 20–22 were not touched.
- A side benefit: the concurrency checks ran on real SQL Server.

## Integration

Codex commits `c606cd3`, `1dbecf4`, `4437a90`, `a5226d5` and `2f338ac` merged with no text conflicts.

Codex wrote these on the commit before Batch 10, so one test still called the old fairness constructor (with the AI client). I updated it to the template-only constructor.

What the merge brought:
- shared free windows (`SharedAvailability`)
- saved suggested date, time and duration
- stable unit prices and fairness snapshots
- `Dist` left empty (no fake distance)
- the richer `GroupPreferenceDto`
- rechecks before generation and locking
- the SMTP loopback sink
- LocalDB fixture isolation

## Fixes in this batch

| Issue | Root cause | Fix |
| --- | --- | --- |
| **City**: Irbid room offered Amman places | City was only a score part, never a filter | Restaurants and activities stay in the room's city (`CandidateService.KeepRoomCity`). If none fit, the room shows "No restaurant in Irbid fits your group yet…" or "Only 1 restaurant…". Trips still use the region. |
| **Price**: every option "About 5.93 JD" | The demo file gives all restaurants one identical 7-dish menu | The importer scales each menu to the middle of the restaurant's own stated range: 16, 19.93, 11.07 and 14 JD. Codex's stable unit price is kept. |
| **Category** "Levantine · Restaurant · Restaurant" | The kind was added even when the category already contained it | `RecommendationService.CategoryLabel` shows each part once. |
| **Shared availability** | No server data | The room summary shows "Times everyone is free: Sat 26 Dec · 18:00–23:00" only once everyone has answered; until then, "Waiting for N more answers". The combine animation counts real shared days. |
| **Group summary** | Partial answers looked final | The budget shows "(2 of 3 answered)". Area is room area, shared area, "Members chose different areas" or "Anywhere in <city>". Diet comes from the server's `dietStatus`. |
| **Option city** | `dist` is now empty | Pages use `item.city`. |

**Ownership note:** `CandidateService`, `RecommendationService` and `DemoProviderImporter` are Codex-area files. I made small, tested changes there because Batch 11 asked me to resolve these issues. Codex should review them.

## Checks

- Build: 0 warnings.
- Tests: **408 passed, 1 skipped, 0 failed** (non-LocalDB). New tests cover the city rule, the category label and the menu scaling.
- 65/65 JS files parse.
- No vulnerable packages.
- LocalDB tests were not run (they create and drop databases).

## Browser regression, all cycles (fresh database)

| # | Cycle | Result |
| --- | --- | --- |
| 1 | Register, verify, login, wrong password, logout, **unverified sign-in refused** | Pass |
| 2 | Amman room, 375/768 wizard, 8 cities, invite ×4, decline, accept ×3, preferences, lock on submit, generate (real Groq, 2.9 s), anonymous voting, tie, revote, lock, brief, .ics, decliner gets 404 | Pass. 3 known non-bugs: a "rooms page shows 4" false check, Complete blocked before the day (business rule), and console errors from deliberate negative tests. |
| 3 | AI and homepage: brief, fairness, compromise, plan sentence, wish preview, Q10 404, logo and navigation, Skip the story, anchors at 3 widths | Pass |
| 4 | Complete (plan date moved to today in the test DB only), Archive, Rooms status (SYNC-08), memory recap | Pass |
| 5 | Pending invitation, "Continue without them?" dialog at 3 widths, cancelled invitation gets 404 and the friendly page (SYNC-01/06), Irbid preference areas | Pass |
| 6 | AI off: rule ranking, template compromise, keyword sentence, honest badges at 3 widths, Irbid room gets **only Umm Qais (Irbid)** | Pass |
| 7 | Batch 11: prices differ, category once, city = Amman, no distance, own date and time, group DTO, room summary at 3 widths, partial-group summary | Pass |
| 8 | Partner: apply with proofs, self-approve refused, admin approves, free month activated, publish gate refuses incomplete profile, unpublished partner hidden, partner hub at 3 widths | Pass |
| 9 | Admin: lands in workspace, sent away from participant screens, 8 admin pages at 3 widths with no overflow, member gets 403 on admin pages and API, suspend ends the open session within a minute, suspended sign-in refused, restore works | Pass |
| 10 | Concurrency (SQL Server): 4 parallel votes from one member count once; two simultaneous locks are serialised (the second is a no-op OK), with exactly one final plan and one notification per member | Pass. My first expectation ("one must fail") was wrong; the code is idempotent by design. |
| 11 | Memories: upload, member can view, non-owner cannot delete, decliner and outsider get 404, signed-out visitor refused, owner deletes and the file is gone, gallery and archive at 3 widths | Pass |

The live AI recap passes the word list but reads awkwardly ("crew gathered at … and was a great day"). Wording quality, not a false claim.

## Master Plan V2 task status

- **Completed (implemented and automated):**
  - C06 (DTO handoff applied)
  - the X04/X08 handoff items from Batch 10: city, price, category
  - SYNC-01/03/05/06/07/08 retests
  - C13 browser regression for the cycles above
- **Partial:**
  - C13: the event-offer cycle is not automated (needs an organiser with event packages).
  - C08: three widths are covered on the main pages, not on every page.
- **Not started here, still outstanding:**
  - AI accuracy suite and backup-model check
  - real SMTP delivery (Codex has a loopback TLS test only)
  - G-10 and G-11
  - legacy photo privacy
  - clean demo data (note: demo menus are now varied only on new imports)
  - Zoom and the weekly digest (guides pending)
  - C16 fresh-install run by Yasmeen
  - codebase cleanup (X16), not started, as asked
- **Personally verified:** none.

## For Codex

1. Review my changes in `CandidateService.KeepRoomCity`, `RecommendationService.CategoryLabel` and `DemoProviderImporter.MenuScale`.
2. Only 5 demo restaurants exist (4 Amman, 1 Irbid), so most cities will show the honest "no restaurant" state. Decide whether the demo data needs more cities.
3. `profile.js` logo still points to `/start` (from Batch 10).

## Risks before the final regression

- Existing development databases keep the old identical menus. Only a fresh import gets the varied prices.
- Rooms 20–22 and their saved recommendations were left as they are.
- The event-offer journey, real SMTP and the personal (manual) run are still open.
