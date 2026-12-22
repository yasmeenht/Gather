# Browser regression 4 (C13): Batch 16

22 Dec 2026. **Automated** Playwright runs by Claude in Microsoft Edge, not Yasmeen's own verification.

| Setup | Code | Port, database |
|---|---|---|
| A | this branch alone | 5317, `GatherBatch16Test` |
| B | this branch + Codex `49fe089` (throwaway merge) | 5318, `GatherBatch16Merged`, with Codex's three migrations and the email limit on |

Both databases were restored from the saved demo backup. The demo, the development database and Rooms 20–22 were not used.

## Results on B (both branches together)

| Part | Result |
|---|---|
| All 15 business cycles | 353 passed. Two old steps no longer apply, see below |
| Ranking, ties and scoring, with 64 of the checks on real AI | 311 passed |
| New rules: budget, fees, distance, cities, recovery, email limit | 74 passed |
| Photos, prices, limit messages, homepage | 23 passed |
| AI health with real calls | 13 passed |
| 47 pages at 375, 768 and 1440 px (141 views) | no script errors, sideways scrolling or broken images |
| Script text placed in about 55 database columns, all 47 pages | never ran. With the old scripts it ran on 5 pages |
| Unit tests (without `LocalDb`) | 427 passed, 3 skipped, 0 failed |

On A: 416 unit tests passed, 3 skipped, 0 failed; the simulated AI replies passed 14 of 14.

**The two old steps:** the script votes on three options in demo room 3. Under the strict budget two of them are no longer
available, so it cannot continue. The same steps passed with other rooms: ties, and a restaurant booking from vote to answer.

After the last small screen fix (`bd6fa96`) the 15 cycles, older results, distance checks and the page sweep were run again. The unit tests, tie, priority, AI, injection
and photo checks ran just before it.

## Fixed during this run

| # | Sev. | Was |
|---|---|---|
| B19 | S2 | Script code in a name or text could run on five views (combine, final plan, room) |
| B20 | S3 | "Over your budget" with a green tick |
| B21 | S3 | New starting-point buttons unreadable (never released) |
| B22 | S3 | One- or two-option rooms showed no distance or unavailable notice |
| B23 | S4 | A member's page asked for manager-only advice and was refused |

## Not tested

Real email, a phone or another browser, an actual AI change to the priorities (only seen with a simulated reply), and a picture refused
by the new photo rule on a real page (the demo data has no member photos).
