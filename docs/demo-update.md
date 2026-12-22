# The updated demo

**Ready on a separate copy.** The running demo (port 5299, `GatherBatch12Demo`) was not touched.

| | |
|---|---|
| Database | `GatherBatch18Demo`, 11 migrations |
| Ready state (backup) | `GatherBatch18Demo-ready.bak` in the SQL Server backup folder. Restored once to prove it works |
| Tested with | the code of `claude/batch15`, port 5323 |
| Accounts | the same demo accounts and passwords |

## The rooms

| # | Room | State | What it shows |
|---|---|---|---|
| 1, 2, 5, 6, 7, 8 | unchanged | as in [demo-guide.md](demo-guide.md) | |
| ~~3~~ | removed from the copy | | Its budget of 15 JD left one option |
| **9** | **Team lunch downtown**, 29 to 31 Dec, budgets 30, 25 and 28 JD | top 3 saved, voting not opened | Three real options: Kanoon 90% (19.93 JD), Nour Al Balad 88% (11.07), Hashem 86% (16). All fit the lowest budget |
| **4** | Board-game night | voting open, one option lost | **Recovery.** Cipher Escape Rooms can no longer be booked. Only Maha can restart the vote with the two others |

Room 9 was made through the real pages and rules. The AI's free limit was used up at that moment, so its order and points come from the C# rules
alone, and the page says so.

## Changed steps in the walkthrough

| Instead of | Do | Say |
|---|---|---|
| 3:30, room 3 | Maha: **room 9**, top 3, "Why these options", then *Start voting* | "The budget is a hard rule: nothing above the lowest budget, fees included. C# gives every point; the AI may only shift how much each part counts." |
| 5:00, room 4 | Maha: **room 4**. Read the yellow notice, press *Restart the vote*. Basel, Ana and Maha vote again, Maha locks | "A saved top 3 never changes. When a place is lost, the group votes again on what is left, and old votes are not reused." |
| after a lock | Maha: *Reserve* | "The date and time come from the locked plan. The page cannot change them, and the server refuses anything else." |
| 8:00, guide | Requests → room 7 → Start, then Confirm | unchanged |
| 9:00, room 8 | Open *Event offers* from the room page, then accept 280 JD | unchanged |

These steps were run from start to finish in a browser by script. A rehearsal by hand is still needed.

## Putting it live (Yasmeen, one sitting, at least a day before)

The running demo reads its pages directly from the `finish/day-v2` checkout, so **merging there changes it at once**. Stop it first.

| # | Step | Check |
|---|---|---|
| 1 | Codex's open S2 defects are fixed, merged and tested again | The latest regression has no failures |
| 2 | Stop the demo. Copy `GatherDemo\app` and `GatherDemo\root` to a dated folder. Keep `final-demo-ready.bak` | `http://localhost:5299` does not answer |
| 3 | Create a recovery branch from `finish/day-v2`, merge the approved branch, publish into `GatherDemo\app` | Unit tests pass |
| 4 | Copy the new `appsettings.json` into `GatherDemo\root` | It contains `MailQuota` |
| 5 | In `start-demo.ps1` and `restore-demo.ps1` change the database to `GatherBatch18Demo` and the backup to `GatherBatch18Demo-ready.bak`. Apply newer migrations if there are any, then back up again | Room 9 opens |
| 6 | If visitors will register, raise `MailQuota:Verification:Ip` for the demo ([why](configuration.md#email)) | A new sign-up gets a code file |
| 7 | Rehearse twice, restoring in between | about 12 minutes each |

**To go back:** stop the demo, check out the recovery branch, put the copied `app` and `root` back, and restore the old backup.

**Dates.** Room 4 is planned for 28 to 30 Dec and room 9 for 29 to 31 Dec 2026. For a presentation after 28 Dec, make both rooms again with later dates.

**Do not claim in the demo:** real email delivery, Zoom, the weekly digest, public hosting, or a measured accuracy for the current AI version.
