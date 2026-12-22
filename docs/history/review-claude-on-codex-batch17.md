# C11: review of Codex's Batch 17 (`14684a9`)

22 Dec 2026, by Claude, on `claude/batch15` after the merge (`c954e64`). Codex owns these files, so nothing was changed in them.
"Shown" means reproduced on a test database with the approved limits. "Read" means found in the code but not run.

## New defects for Codex

| # | Sev. | Problem | Evidence | Where | Suggested fix |
|---|---|---|---|---|---|
| R18-01 | **S2** | **The 13th person on one network cannot sign up, and is not told.** The network limit is 12 an hour and is now on by default. Class, office and phone-network users share one address | Shown: 13 sign-ups in a row; number 13 lands on "check your inbox" with 0 rows in `users` | `AccountController.Register` (line 102), `appsettings.json` | Same cause as R17-03, now reachable in normal use. Create the account and let "resend" send the code later, or show "Too many sign-ups, try again later" (the network limit reveals nothing about an email). **Demo risk** if visitors register on the room's Wi-Fi |
| R18-02 | S3 | **A refused invitation uses up the limit.** The limit is taken before "already invited" is checked | Shown: the same invited address four times → 400, 400, 400, 429 | `RoomService.InviteEmailAsync` (185), `InviteUserAsync` (246) | Check the address and the member row first, then take from the limit |
| R18-03 | S3 | **Someone who registers with an email that already has an account waits for nothing.** The neutral answer is right, but the owner is never told | Shown: same page for a new and an existing email, no message for the existing one | `AccountService.RegisterAsync` (72) | Send the owner "You already have an account" with login and reset links, under the same limit. The page now explains this case |
| R18-04 | S4 | A locked-out person reads "That code isn't right or has expired", also when the code is right | Read | `AccountService` verification | Keep it neutral. The page now says to wait ten minutes after several wrong codes |
| R18-05 | S4 | The partner settings "email alerts", "auto-reply" and "show prices" are stored and never used | Read: no service reads them | `Partner`, `HubService` (219) | Remove them, or implement them. Unused wording was removed from the page |

## Earlier findings

| # | State at `14684a9` |
|---|---|
| R17-02 valid vote thrown away | **Fixed.** 409 while the round or its leaders are available |
| R17-08 limit off by default | **Fixed**, with the approved numbers |
| R17-10 old rows never deleted | **Fixed.** 64 expired rows per call |
| R17-03 sign-up over the limit | **Open**, and more likely now: see R18-01 |
| R17-09 using up another person's limit | Open. The network is checked first, but three requests still block an address for an hour |
| R3 different time than the plan | **Fixed**: refused for restaurants and guides |
| R17-01, 04, 05, 06, 07, 11, 12, 13, 14, H5, H7, R2, R5, R7, R8 | Not part of this commit. Codex is working on them separately |

## Checked and correct

| Rule | Result |
|---|---|
| Restaurant and guide: another day or another time → 400 "Use the date and time on the locked plan." Activities still use their session | passed |
| A vote sent for an old round → 409, nothing saved. The next click counts | passed |
| Recovery while everything is available → 409; after a real loss it works | passed |
| Invitations: eight an hour for one sender, then 429 | passed |
| New and existing emails see exactly the same page after sign-up | passed |
| The limit is one short transaction under a lock. No email is sent while it is held | read |
| Arabic wishes reach the model unchanged and only fixed labels come back | read, unit tests |
