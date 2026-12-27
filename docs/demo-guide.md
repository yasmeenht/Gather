# Demo guide (about 12 minutes)

> This guide belongs to the **submitted version** (`submission/final`). In the present version, event offers became the
> Event Studio, trips are complete tours, and "Inquiries" is now **Requests**.
>
> The **present version** is shown in a protected online demonstration with invented data. It has a guided demo with 36 stops and a free mode
> with prepared accounts. Evaluators receive the address and the access password from the author.

This is the walkthrough of the prepared demonstration: database `GatherFinalDemo`, address `http://localhost:5300`.
The prepared database, its photos and its passwords are private and are **not** in this repository. After a new clone, use
`--import-demo-providers` and `--seed-demo` instead ([README](../README.md#getting-started)).

| Script in `tools/demo/` | What it does |
|---|---|
| `start-demo.ps1` | Starts the published copy on port 5300 |
| `restore-demo.ps1` | Puts the demo database back to its prepared state. Stop the demo first |
| `backup-demo.ps1` | Saves the current state under a new name; an existing backup is never overwritten |
| `move-dates.sql` | Moves the open plans forward by whole weeks, for a later presentation |

The scripts refuse a database without "Demo" in its name.

## Before you start

1. Run `tools\demo\restore-demo.ps1`, then `tools\demo\start-demo.ps1`.
2. Open **three separate browser windows**, so the roles do not sign each other out: Maha in a normal window, the partner in an InPrivate window,
   the admin in another browser.

| Who | Used for |
|---|---|
| Maha Al-Masri, manager | Most of the demo |
| Basel Saleh, Ana Haddad, Dana Khalil, members | Voting; showing what a member cannot do |
| Cida Nasser, member | Has not answered yet in room 2 |
| Kanoon Fireside Grill, restaurant | Confirmed reservation of room 5 |
| North Trails Guiding, Rami Odeh, guide | Confirms the request of room 7 |
| Bright Day Events, Leen Barakat, organiser | The offer waiting in room 8 |
| Adam Qasem, admin | Partners, reports, statistics |

## The rooms (all Maha's)

| # | Room | State | Page |
|---|---|---|---|
| 1 | Weekend brunch with old classmates | 3 invitations pending | `/Rooms/Invite/1` |
| 2 | Friday dinner in Jabal Amman | 2 of 4 answered | `/Rooms/Details/2` |
| 3 | Team lunch downtown | Top 3 saved, voting not opened | `/Recommendations/Index/3` |
| 4 | Board-game night in Weibdeh | Voting, one option was lost | `/Voting/Index/4` |
| 5 | Basel's birthday dinner | Locked, restaurant confirmed | `/FinalPlan/Index/5` |
| 6 | Games night after exams | Completed, album with 4 photos | Archive → the album |
| 7 | North Jordan day trip | Locked, guide request waiting | `/FinalPlan/Index/7` |
| 8 | Lina's graduation party | Offer of 280 JD waiting | `/Rooms/Details/8` |

## The walkthrough

| Time | Who | Show | Say |
|---|---|---|---|
| 0:00 | Maha | **Dashboard** and **Rooms**: every room with one next action | One shared rule decides the next step; the server enforces it |
| 1:00 | Maha | **Room 1**: pending invitations | Nobody's answer is skipped without a decision: wait, or continue without them |
| 2:00 | Cida | **Room 2**: open Preferences, type a wish, for example "somewhere quiet, not too expensive" | AI reads the wish into chips. It never chooses a place |
| 3:30 | Maha | **Room 3**: three real options, prices, side-by-side table, "Why these 3". Press *Start voting* | The lowest budget is a hard limit, but the page never says what it is. C# gives every point; the page shows the order only |
| 5:00 | Maha, Basel, Ana | **Room 4**: read the notice, *Restart the vote*, all three vote, Maha locks | A saved top 3 never changes. If a place is lost, the group votes again on the rest. Votes stay secret: only totals, after the last vote |
| 6:30 | Maha, then Kanoon | **Room 5**: final plan, share text, calendar. Then the restaurant's own page | The date and time come from the locked plan. The server refuses anything else |
| 8:00 | Rami | Partner page → Inquiries → room 7 → *Start*, *Confirm* | A partner sees only their own requests, and no budgets |
| 9:00 | Maha | **Room 8**: *Event offers* → accept 280 JD | The server calculates the total and refuses an old version of an offer |
| 10:00 | Maha, Ana | **Room 6**: album, recap. Ana reports a photo | The recap's facts are filled in by C# |
| 11:00 | Adam | **Reports**, **Partners**, **Statistics → AI health** | The admin decides, the AI only suggests. Admins cannot open a room |

Rooms 3, 4, 7 and 8 can be used once. After a rehearsal, run `restore-demo.ps1`.

## If something goes wrong

| It happens | Do |
|---|---|
| An AI answer does not come (free limit of Groq) | Go on: the rule or template answers instead. This is the design, and AI health counts it |
| You were signed out | Two roles share one browser window. Sign in again, use separate windows |
| A room is already used | Stop, `restore-demo.ps1`, start: under a minute |

## Honest answers

- **Room 3** has a real AI answer: from the wishes it raised the importance of *budget* (15 → 20) and *setting* (10 → 15) and lowered *dates* and *hours*
  (20 → 15). C# then gave every point.
- **Rooms 4 and 7** were ranked on an earlier version, when the AI still gave the points. A saved result keeps its label.
- **Dates:** the planned dates were moved later in the database, and room 6 back, so that the plans are in the future and the album can exist.
- **Partners** are example businesses with stock photos.
- **Not finished:** real email delivery and public hosting. Jitsi calls and the weekly digest are built but switched off: say so, do not show them as live.
