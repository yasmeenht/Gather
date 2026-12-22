# Updating the demo and rehearsing it

**Not done yet.** The running demo (port 5299, `GatherBatch12Demo`) was not touched. Tried on a copy of its backup, `GatherBatch17Rehearsal`:
the migrations ran, and rooms 1 to 8 opened without errors.

## Before you begin

- The demo reads its pages directly from the `finish/day-v2` checkout. **Merging there changes the running demo at once**, while its server
  part stays old. So stop the demo first, and merge, build and migrate in one sitting.
- Do this at least a day before the presentation, and only after Codex's open defects are fixed and tested.

## Steps

| # | Step | Check |
|---|---|---|
| 1 | Stop the demo (Ctrl+C in its window) | `http://localhost:5299` does not answer |
| 2 | Back up the database `GatherBatch12Demo` to a **new** file name. Copy `GatherDemo\app` and `GatherDemo\root` to a dated folder | Both exist. Keep the old `final-demo-ready.bak` |
| 3 | Create a recovery branch from `finish/day-v2`, then merge the approved branch | Unit tests pass |
| 4 | Publish the app into `GatherDemo\app` | Build without errors |
| 5 | Apply the migrations: `dotnet ef database update --project MasterpieceMVC --connection "<demo connection>"`. **Read the database name twice** | 11 rows in `__EFMigrationsHistory` (more if Codex adds some) |
| 6 | Add the approved `MailQuota` numbers ([configuration.md](configuration.md#email)) | Inviting someone still works |
| 7 | Start with `start-demo.ps1` and prepare the rooms below | |
| 8 | Back up again as the new "ready" file, and change the file name in `restore-demo.ps1` | Restore once and open room 3 |

**To go back:** stop the demo, check out the recovery branch, put the copied `app` and `root` back, and restore the old backup.

## What changes in the prepared rooms (seen on the copy)

| Room | What you will see | Do |
|---|---|---|
| 3 Team lunch | Budget 15 JD. Kanoon (19.93), still marked best match, and Hashem (16) say "No longer available". Only Nour Al Balad is left | Make a new lunch room with budgets of **25 JD or more** |
| 4 Board games | Cipher Escape Rooms (12) is no longer available. The two others can be voted for, and Maha sees "Restart the vote" | Keep it to **show** the recovery, or make a new room with higher budgets |
| 5, 6, 7 | Unchanged. Room 7 now says "Free entry" | Nothing |
| 1, 2, 8 | Unchanged | Check that Bright Day Events serves the city of room 8 |

New rooms go through the real pages: create, invite Basel and Ana, all three answer, find the top 3. They use the new scoring, so the explanation is simpler too.

Optional: add map coordinates to four or five Amman places, otherwise distance has nothing to show.

## Rehearsal (do it twice, about 25 minutes each)

1. Restore the ready state and start the demo. Open three separate browsers: manager, provider, admin.
2. Follow [demo-guide.md](demo-guide.md) with a timer, using the new rooms instead of 3 and 4.
3. Check each point: top 3 opens · three votes reveal the result · plan locks · calendar downloads · guide confirms · event offer accepted · report triage appears.
4. Turn the internet off for one AI step and practise the sentence "this is the fallback".
5. Write down anything that took longer or looked wrong. Fix the data, not the code, on the last day.
6. Restore the ready state again. A rehearsal uses the rooms up.

**Do not claim in the demo:** real email delivery, Zoom, the weekly digest, public hosting, or a measured accuracy for the current AI version.
