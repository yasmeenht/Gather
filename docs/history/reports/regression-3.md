# Browser regression 3 (C13): new scoring

22 Dec 2026. **Automated** Playwright run by Claude, not Yasmeen's own verification. Branch `claude/batch15` with Codex through `98ffffc`.

**Setup:** port 5316, a new database `GatherBatch15ScoreTest` (restored from the saved demo backup), its own `App_Data`, Microsoft Edge.
The development database, the demo, earlier test databases and Rooms 20–22 were not touched.

## Results

| Part | Result |
|---|---|
| Unit tests (without `LocalDb`) | 416 passed, 3 skipped, 0 failed |
| All 15 cycles (same scripts as [regression-2.md](regression-2.md)) | 371 passed, 2 failed (both are H1, the "0 JD" wording) |
| Ranking and scoring checks | 311 passed, 0 failed |
| Screens with simulated AI replies | 14 passed |
| AI health with real calls | 12 passed |
| Page sweep: 47 pages at 375, 768 and 1440 px | no script errors, sideways scrolling or broken images |

Two scripts stopped once: the test manager had used up the 30 fairness views allowed per hour, and the script waited for that request.
They passed completely after a restart, which resets the counter. This is not an app fault.

## Does the order match the scores?

For every new result the checks read the saved values and the page, and compare both:

- the order is highest score, then date, time and name;
- the five base points plus the six parts equal the percentage;
- all options use the same maximums, each from 5 to 35, 95 in total, moved by 5 at most;
- the page shows the same order and totals, for the manager and for a member, at three widths.

| Case | Maximums that moved | Saved order |
|---|---|---|
| No wish | none | Nour 95, Hashem 93, Sufra 93 |
| Budget matters most | budget 15 → 35 | Nour 89, Hashem 85, Sufra 85 |
| Interests matter most, budget doesn't | interests 15 → 35, budget 15 → 5 | **Hashem 98, Nour 98**, Sufra 98 |
| Setting matters most, city doesn't | setting 10 → 26, city 15 → 5 | Nour 96, Hashem 94, Sufra 94 |
| All prices made equal | none | Hashem 97, Kanoon 97, Nour 97 |

So changed priorities change the scores and can change the winner, and ties are always ordered the same way. The page explains the tie rule.
In this table the priorities were written into the test database and the AI was off. That a ninth-placed option can win is covered by a unit test.

**Real AI:** two groups with wishes got an answer from the backup model (the main one was at its limit). Both times it kept C#'s maximums.
A group without wishes did not call the AI. **An adjustment made by the real AI was therefore not seen**; that screen was checked with a simulated reply.

## Older results

Rooms 3, 4 and 7 (AI) and 5 and 6 (rules) were saved by the older method. Their rows, order and percentages are unchanged, and they keep
the older wording. Room 3 still shows 81% above 82%: it is the AI's old order, and saved results are never recalculated.

## Bugs fixed

| # | Sev. | Steps | Was | Fix |
|---|---|---|---|---|
| B16 | S3 | Top 3 of a room with one or two options | No score, badge or explanation | "Why this one" / "Why these 2" added |
| B17 | S4 | Same page, activity room | "2026-12-23 · 18:00" | "Wed 23 Dec · 18:00", also on the cards and in the session details |
| B18 | S4 | Same page after the Gather is over | Still offered "Ways to get unstuck" | Shown only before voting |

## Open, for Codex

| # | Sev. | State |
|---|---|---|
| H1 | S3 | Open: free places show "0 JD per person" (needs decision 6 in [master-plan-status.md](../planning/master-plan-status.md)) |
| H2 | – | **Fixed** by `98ffffc` ("This opens on Day 7") |
| H3 | S4 | Open: "You can complete it after the day", although the day itself is allowed |
| H4 | – | **Fixed** for new results; older saved results stay as they are |
| H5 | S4 | Open: a wish is sometimes only partly understood |
| H6 | S4 | New: the comment at `RecommendationService.cs:410` reads "Replaying a saved eligible" (a word replaced by accident) |
| H7 | S4 | New, to consider: a change to **any** eligible place while the top 3 is being made now asks the manager to try again; before, only a change to a chosen place did. Correct, but likelier when there are many places |
| R1, R4 | – | **Fixed** by `98ffffc` |
| R2, R3, R5, R7, R8 | S3–S4 | Open, see [review-claude-on-codex.md](../reviews/review-claude-on-codex.md) |
