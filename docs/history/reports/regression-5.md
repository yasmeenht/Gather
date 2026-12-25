# Browser regression 5 (C13): Batch 17

22 Dec 2026. **Automated** Playwright runs by Claude in Microsoft Edge, not Yasmeen's own verification.
Code: `claude/batch15` with Codex's `49fe089`. Port 5319, database `GatherBatch17Test`, restored from the demo backup and moved to 11 migrations.

| Part | Passed | Failed |
|---|---|---|
| All 15 business cycles, run on the final code | 353 | 0 (two old steps no longer apply, see below) |
| New rules: budget, fees, distance, cities, recovery, email limit | 74 | 0 |
| Photos, prices, limit messages, homepage | 23 | 0 |
| Scoring: older results 103, priorities 124, ties 20, live AI 64 | 311 | 0 |
| Simulated AI replies | 14 | 0 |
| AI health with real calls | 12 | 0 |
| Member photos and organiser cities, end to end | 28 | 0 |
| Fixes of this batch: loading errors and keyboard 26, restarting a vote 25 | 51 | 0 |
| Fresh install ([fresh-install.md](../../fresh-install.md)) | 51 | 0 |
| Unit tests (without `LocalDb`) | 427, 3 skipped | 0 |

- **47 pages at 375, 768 and 1440 px (141 views):** no script errors, sideways scrolling or broken images.
- **Script text in stored names and texts:** never ran on the 47 pages.
- **Accessibility at 375 and 1440 px (94 views):** every field has a label, everything clickable works with the keyboard, admin text has enough contrast.
- **Every page with its API failing (47 views):** no script errors. The admin pages were wrong; fixed below.

**Old steps:** the script votes on three options in demo room 3 and then books its restaurant, but the strict budget leaves one option. The same
steps passed in other rooms. One old check expected the starting point with three decimals; it now has two on purpose (B27).

The 15 cycles, unit tests, 47 pages, photos, prices, distance and vote checks ran on the final code, the cycles on a second fresh copy
(`GatherBatch17Rehearsal`, port 5321). Scoring by priorities, older results and organiser cities ran before the small page fixes below,
which do not touch them.

## Fixed in this batch (`3238d70`)

| # | Sev. | Was |
|---|---|---|
| B24 | S2 | Admin Settings showed default values when loading failed. Saving would have replaced the real site rules |
| B25 | S3 | Users, Rooms, Places, Partners and Reports said "No matching…" or "All clear" when loading failed |
| B26 | S2 | "Restart the vote" was offered although the winner could still be booked (server side: R17-02) |
| B27 | S2 | The starting point was sent with about 100 m precision (server side: R17-01) |
| B28 | S3 | Gallery photos could not be opened with the keyboard |
| B29 | S4 | The profile link had no name once a member had a photo; grey admin text was too light |

## Not tested

Real email, a phone, another browser, a screen reader, and a real AI answer that changes the priorities (only simulated).
