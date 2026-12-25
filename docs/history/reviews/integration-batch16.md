# Joining Batch 16: frontend and backend

> **Done in Batch 17** (merge `23d3514` on `claude/batch15`). Kept as history. For the demo and `finish/day-v2` use [demo-update.md](../reports/demo-setup.md).

`claude/batch15` (frontend) + `codex/day-v2` at `49fe089` (backend). A trial merge had no conflicts, built without warnings and passed
[regression 4](../reports/regression-4.md). If Codex commits again, repeat the trial first.

## Steps

1. Create a recovery branch from `claude/batch15`, then merge `49fe089` into it. Run the unit tests.
2. **Back up the database.** Then apply three migrations: `Batch16CoverageGeographyAndQuotas`, `Batch16MandatoryFees`, `Batch16VoteRoundKind`.
3. Add the email limit settings. Without them **the limit is off**. With `Enabled` on, a missing or zero number blocks every email of that kind.

   ```json
   "MailQuota": {
     "Enabled": true,
     "Invitation":   { "WindowMinutes": 60, "Sender": 40, "Recipient": 6, "Ip": 200 },
     "Verification": { "WindowMinutes": 60, "Recipient": 6, "Ip": 200 },
     "Reset":        { "WindowMinutes": 60, "Recipient": 6, "Ip": 200 }
   }
   ```

   These are the numbers used in the test, not an approved choice.
4. Prepare the data: confirm "Entry is free" for places that really are free (a stored 0 now reads "Price unavailable"), add map coordinates
   where distance should count (the demo data has none, so distance filters nothing), and check each organiser's cities.
5. Check rooms in the top 3 or voting stage. Saved results do not change, but options above the lowest budget show "No longer available".
   This happens in demo rooms 3 and 4 and may happen in Rooms 20–22. Decide which rooms the demo should use.
6. Merge into `finish/day-v2`, rebuild and rehearse, only when Yasmeen says so.

## For Codex

| Item | Where |
|---|---|
| Add the `MailQuota` section (with approved numbers) | `appsettings.json` |
| Three comments still mention the deleted `rooms.json` | `RoomsApiController.cs:14`, `RoomDtos.cs:6`, `RoomQueryService.cs:12` |
| Still open: H5, H7, R2, R3, R5, R7, R8 | [regression-3.md](../reports/regression-3.md#open-for-codex), [review-claude-on-codex.md](review-claude-on-codex.md) |
| AI accuracy (X10) not measured for the current version | [ai-benchmark.md](../../ai-benchmark.md) |

Fixed by `49fe089`: H1 (price wording), H3 ("on or after the planned day"), H6 (comment).
