# Demo guide (about 12 minutes)

Database `GatherFinalDemo`, address `http://localhost:5300`. How it is started, reset and moved to other dates: [demo-update.md](demo-update.md).
Passwords are in the private file `C:\Users\user\GatherDemo\DEMO-ACCOUNTS.md` (outside Git).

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
| 1 | Weekend brunch with old classmates | 3 invitations pending | `/pages/invite/invite.html?room=1` |
| 2 | Friday dinner in Jabal Amman | 2 of 4 answered | `/pages/room/room.html?room=2` |
| 3 | Team lunch downtown | Top 3 saved, voting not opened | `/pages/recommendations/recommendations.html?room=3` |
| 4 | Board-game night in Weibdeh | Voting, one option was lost | `/pages/vote/vote.html?room=4` |
| 5 | Basel's birthday dinner | Locked, restaurant confirmed | `/pages/final/final.html?room=5` |
| 6 | Games night after exams | Completed, album with 4 photos | Archive → the album |
| 7 | North Jordan day trip | Locked, guide request waiting | `/pages/final/final.html?room=7` |
| 8 | Lina's graduation party | Offer of 280 JD waiting | `/pages/room/room.html?room=8` |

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
