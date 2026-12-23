# Browser regression 9 (C13): final functionality

23 Dec 2026. **Automated** runs by Claude in Microsoft Edge, not Yasmeen's own verification. Code: `claude/batch15` with Codex's `0a07420`, then again after the merge into `finish/day-v2`.
Databases: `GatherBatch18Test` (port 5322), `GatherFinalFresh3` (5324, empty start), `GatherFinalDemo` (5300, the published demo).

| Part | Passed | Failed at the end |
|---|---|---|
| Unit tests (without `LocalDb`) | 470, 3 skipped | 0 |
| The 15 business cycles | 392 | 0 |
| Rules: lost options, old pages, prices, regions, free entry, limits, restarts, withdraw, decline, sign-up, partner settings | 202 | 0 |
| **New:** video calls, weekly summary opt-in, admin settings, restoring a hidden listing | 85 | 0 |
| Every tab of the four partner types, with real saving | 114 | 0 |
| Partner application, subscription, public partner pages | 56 | 0 |
| No score, budget or other member's answers on the planning pages | 57 | 0 |
| All admin pages, with partner control and AI health | 127 | 0 |
| Fresh installation | 61 | 0 |
| Final demo, from start to finish, after a real restore | 41 | 0 |
| **Browser checks together** | **1135** | **0** |

- **Video calls** were tested with a pretend call server inside the test browser: secret room name, right people, right time, new address after a change, cancelling,
  switched off by the admin, three widths. **No real Jitsi call was made.**
- **Weekly summary:** two starts of the scheduler, emails written to files. Two members had opted in: two emails with only their own actions, none after a restart, none
  for an admin who had opted in. **No real email was sent.**
- **Migration:** from the older demo's 8 migrations to 12, from an empty database to 12, and on a copy of the real development database (1,545 rows in 55 tables unchanged).
- **Every page at 375, 768 and 1440 px (47 pages, 141 views):** no script error, sideways scrolling, broken picture or dead link. On a phone, a few links are lower than 24 px.
- **Every page with its API failing, contrast (94 views), script code in every stored text:** no real failure.
- **Real AI:** measured on the final code. All 56 wishes answered; held-out set 92% precision and 88.5% recall: [ai-benchmark.md](ai-benchmark.md).

## Again after the merge

`finish/day-v2`, new test database, new demo build: **470 unit tests and 1,074 browser checks passed**, none failing at the end. All 15 cycles, the four partner types, all admin
pages, the new features, the approved email limits and the demo. Not repeated, because the pages were the same: fresh installation, contrast, every page at three widths, stored script code.
The merged app also ran on a migrated **copy of the real development data**: Rooms 20, 21 and 22 open for their members only, with the same saved options.

## Found and fixed

| # | Sev. | Was | Fixed by |
|---|---|---|---|
| B47 | S3 | On a phone the bottom menu covered the lower part of a call, where the microphone and hang-up buttons are, and of every dialog on the room page | page |
| B48 | S3 | A dish the restaurant had hidden itself said "Hidden by Gather" and offered a review | page |
| B49 | S3 | Publishing the program also copied the older partner photos into its public folder | project file |
| B50 | S2 | An older photo of an unpublished partner could be opened by anyone with an odd address such as `/uploads//hub/…` | `PublicFiles.cs`, 15 unit tests; originals moved out of the public folder |

Still open: [handoff-codex-final.md](handoff-codex-final.md). No S1, S2 or S3.

**Failures on the way** came from the scripts: fixed room numbers, a group free only on a day without a session, and an email limit that is now reached by cancelling and
inviting again. They were corrected and run again. The run before this one: [history/regression-8.md](history/regression-8.md).

## Not tested

A real mailbox, a real Jitsi call with camera and microphone, a phone, another browser, a screen reader, the setup inside Visual Studio, and many people at the same moment.
