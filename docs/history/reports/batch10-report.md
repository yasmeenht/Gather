# Batch 10 report (Claude) · 21 Dec 2026

**Commits on `finish/day-v2`:**
- `8cf4758` AI
- `b5ecbb0` frontend
- `ad861a3` docs, C11 and C16
- this report (separate commit)

**Safety branch:** `backup/finish-day-v2-before-batch10` at `dc7e3e7`.

Nothing was pushed, and the commits have no co-author trailers. Not committed: the tracker, `appsettings.Development.json`, `.claude/launch.json` (local test profiles) and the audit screenshots.

**Three kinds of evidence, kept apart:**
- **Implemented**: code was written.
- **Automated**: Playwright (Edge) on an isolated instance (port 5299, database `GatherBatch10Test`, demo providers imported), at 375, 768 and 1440 px.
- **Personal**: Yasmeen's own testing. **None of this batch has been personally verified yet.**

Rooms 20–22 and the development database were not touched. Codex's database was not used.

## Task status

| ID | Status | Evidence |
| --- | --- | --- |
| C02 homepage and navigation | Implemented and automated | The logo is `/` everywhere I own. Signed-in users see Dashboard, + New Gather and their avatar on the homepage. The Dashboard link keeps the session. Skip the story, `#features` and the D7 wording pass at all 3 widths. The member admin page is 403. Old assets were audited, not deleted (D2 pending). |
| C03 preferences | Implemented and automated | The locked view shows a status chip, "Your answers", and "Area and distance" (e.g. "No area preference · within 12 km") at all 3 widths. The default area is no longer forced to Jabal Amman (root cause in `configure6Review`). All 8 cities are offered. An Irbid room offers only "Anywhere in Irbid". The false travel-time claim is gone. Drafts save; submit locks at once (409 on a change). The wizard footer doesn't overlap at 375 or 768. |
| C06 group summary and options | Implemented and automated (partial) | No fake chips before anyone submits. Shows "Lowest submitted budget" and "No dietary requirements". The planning window and shared free days are separate rows. No invented distance. Each option shows its own day and time. "Amman ·" duplicates removed. The map shows real areas, "not to scale". White-on-yellow fixed: the finished orb now uses ink text. **Partial:** shared free days and member areas still need Codex's DTO fields. |
| C05/C07/C09/C10, Q1–Q4 AI | Implemented, automated, real Groq | Live replies invented claims (brief: "enjoy activities all day… we'll cover the cost"; recap: "warm day… we all were happy"). Now: brief lines come from C#, the AI writes only a plain-word share, the recap allows plain words only, the compromise AI only orders C#'s text, and fairness is always the template. Compromise is cached for 30 minutes. New hourly limits: compromise 20, fairness 30 (429). With AI off: rule ranking, "Rule ranked" badge, template compromise, keyword plan sentence, no wish labels. Q10 is still 404. |
| C12/Q5 polish (SYNC) | Automated | SYNC-01: decliners and cancelled invitees can't accept (API 404). The room link shows a new friendly "no longer available" 404, the same page as for an unknown room. SYNC-03: OK. SYNC-05: OK. SYNC-06: the "Continue without them?" dialog shows and Keep waiting closes it at all 3 widths; confirming cancels pending invitations. SYNC-07: members get 403 for generate and invite. SYNC-08: after Complete, the room is in the Archive and no longer shows setup in Rooms. The test plan date was moved to today in the test database only. |
| C08/C13 browser run | Preliminary, automated | Covered: register, verify, login, wrong password, logout, roles, create, invite, accept, decline, cancel, preferences, manager-only generate, real AI and fallback, Why these, fairness (manager only, 403 for members), anonymous voting with a tie and revote, lock, brief, .ics, decliner 404, complete, Archive, recap. **Not covered:** partner and admin journeys, gallery uploads, unverified-login refusal, SQL concurrency, real SMTP. |
| C11 security review | Done (report) | `docs/batch10-security-review.md`. No must-fix vulnerability. One must-fix product bug (M1). Five should-fix and four nice-to-have items. |
| C16 fresh install | Prepared, not run | Launch profile "Fresh database (GatherFresh)" on port 5226, plus `docs/fresh-install.md`. The dev database is untouched. Yasmeen still has to run it. |

## Checks

- Solution build: 0 warnings.
- Tests: **378 passed, 1 skipped, 0 failed** (non-LocalDB).
- 64/64 JS files parse.
- No vulnerable packages.
- 0 co-author trailers.

## Codex handoffs

1. **M1 (must fix):** a room in Irbid ranked two Amman places at #2 and #3. The scores show "In another city", city 0, and still 81–83 % match. It should filter by the room's city, or show an honest "not enough places" state (this is the outstanding *unavailable-recommendation recovery*).
2. The same price on every option ("About 5.93 JD", `estimatedSpend` = 4 × 5.93); in the first run, the same "why" text and score of 98.
3. The category is built as "Restaurant · restaurant". The pages de-duplicate it now; the server should too.
4. The `GroupPreferenceDto` needs shared free days and members' areas so the summary can show them.
5. `profile.js`: the logo still points to `/start`. Change it to `/`.
6. FYI: I edited `PlanBriefService.cs` and `FairnessCalculator.cs`, wording scope only. FairnessService no longer takes `AiTextClient`.
7. Should-fix from C11: forwarded headers for HTTPS behind a proxy; caching of the maintenance flag; duplicate photo rows.

## Risks and outstanding before the full regression

- AI accuracy tests are only partial: the recap and brief pass only under the word lists.
- Backup-model check, SQL Server concurrency, real SMTP, G-10 and G-11, legacy photo privacy, clean demo data, Zoom and the weekly digest are all still outstanding.
- A stray LocalDB instance (PID 56964) was started by an early `dotnet run` attempt of mine and left running. Stopping it was refused, so stop it from Visual Studio or `sqllocaldb` if it's unwanted.
- `recommendations.js` still contains an unreachable combine view with made-up facts. Remove it in the X16 cleanup.

## Progress delta for ChatGPT

- Implemented and automated this batch: C02, C03, C05, C07, C09, C10, C12, Q1–Q5, plus SYNC-01/03/05/06/07/08 retests.
- Partial: C06 (waits on the DTO), C08/C13 (preliminary; partner, admin and concurrency missing).
- Report only: C11.
- Prepared: C16.
- Personally verified: none.
