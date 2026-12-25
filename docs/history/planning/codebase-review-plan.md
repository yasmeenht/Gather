# Gather: junior-friendly whole-codebase review plan

> **History.** The cleanup started in Batch 13 and continued in Batch 14. Current state: [final-review.md](../reports/final-review.md).

This is a plan only. The review has not started, and no broad refactoring is allowed until the
functional checkpoint is signed off after manual testing. X13 (Codex's independent review of
Claude's AI code) stays separate and pending: this plan does not replace that second opinion.

## Goal

Every file should be explainable by a junior developer in two minutes: what it does, who calls it,
which rule it enforces. The review finds bugs, security gaps, dead code, over-engineering, unclear
names and missing tests, and ranks each finding **must-fix / should-fix / nice-to-have**.

## Rules for the review

- Read-only first. Each finding gets a file and line, a one-sentence problem and a short, simpler
  suggestion. Fixes come later, in small commits, one theme at a time, each with a test.
- Never change behaviour while "simplifying". If a simplification changes an answer, it is a bug fix
  and gets its own test.
- Keep the security rules: mandatory email verification, sealed anonymous voting, strict role
  separation (admins never participate), locked preferences after voting, owner-only partner data.
- No migrations, no data changes, and no renaming of public JSON fields (the pages depend on them).

## Order (most important first)

| # | Area | Files | What to look for |
|---|------|-------|------------------|
| 1 | Access rules | `Services/Accounts/*Filter*`, `Areas/Admin/Controllers/AdminControllerBase.cs`, `Controllers/Api/*` | Every endpoint: who may call it, 404 vs 403, admin kept out of rooms |
| 2 | Planning core | `Services/Rooms/PreferenceService.cs`, `RoomService.cs`, `VotingService.cs`, `FinalPlanService.cs`, `RoomStageGuard.cs` | Stage rules, locks and transactions, sealed vote results |
| 3 | Matching | `Services/Matching/CandidateService.cs`, `RuleScorer.cs`, `RecommendationService.cs`, `ConflictFinder.cs`, `FairnessCalculator.cs` | One clear filter per step, LINQ a junior can read, no hidden policies |
| 4 | AI layer | `Services/Ai/*`, `Services/Partners/ListingDraftWriter.cs`, `DescribeSearch.cs`, `Services/Admin/ReportTriage.cs`, `Services/Rooms/PlanBriefService.cs` | Same pattern everywhere: C# facts → AI words → checked → template. One shared "is this text safe" check. What leaves the server |
| 5 | Partners and subscriptions | `Services/Partners/*`, `Services/Subscriptions/*` | Lifecycle states, visibility, publication gate |
| 6 | Admin | `Services/Admin/*`, `wwwroot/pages/admin/*` | Leftover prototype code, honest settings, maintenance mode |
| 7 | Pages (JS) | `wwwroot/pages/*/*.js`, `wwwroot/assets/*.js` | Duplicated helpers (avatar, escape, photo) copied into many pages; escaping of every value put into HTML |
| 8 | Tests | `MasterpieceMVC.Tests/*` | Each rule has one clear test; shared state between parallel tests (see the seeder fix) |

## Known candidates already noticed (not yet fixed)

- **Duplicated page helpers.** `renderAvatar`, `escapeHtml`, photo and icon helpers are copied into
  about ten page scripts. A shared file would make fixes like G-13 one change instead of ten.
  Should-fix, after manual testing.
- **`RecommendationService.Generating`.** A static guard keyed only by room id. Correct with one
  database, but tests had to run the seeder alone. Nice-to-have: key it by database or move it to a
  scoped lock.
- **AI quotas are in memory.** They reset on restart and are per server. Fine for a single-server
  demo. Record before deploying (Q14).
- **`AiApiController`.** It now hosts eight features. Fine, but each action should stay a one-liner
  that calls a service.

## Output

`docs/review-whole-codebase.md`: one table per area (file, line, finding, rank, suggested fix), then
a short "explain it to a junior" paragraph per area. The accepted must-fix and should-fix items
become small fix batches (C15 / C14 / X17 in the master plan).
