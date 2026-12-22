# Demo guide: backend follow-up (about 12 minutes)

> This guide matches the demo that is **running now** (`finish/day-v2`). For the newer version use the prepared copy and the changed steps in
> [demo-update.md](demo-update.md): room 3 is replaced by **room 9**, and room 4 shows how a group recovers a lost option.

Everything below was prepared through the app's real flows in the demo database `GatherBatch12Demo`.
Passwords are in the private file `C:\Users\user\GatherDemo\DEMO-ACCOUNTS.md` (outside Git).
How the AI parts work: [ai-features.md](ai-features.md).

## Before you start (2 minutes, before the call)

1. Close any Visual Studio run that uses port 5299.
2. Optional, to reset to the prepared state: run `C:\Users\user\GatherDemo\restore-demo.ps1`.
3. Start the app, built from the latest integrated code (commit `ab2510a` on `finish/day-v2`):

   ```powershell
   C:\Users\user\GatherDemo\start-demo.ps1
   ```

4. Open `http://localhost:5299`. Use **three browser windows** so the roles never overwrite each other's
   sign-in: a normal window for **Maha** (manager), an InPrivate window for the **provider**, and a
   second browser or profile for the **admin**. To switch role inside a window, use the profile menu →
   Log out, then log in as the other account.

## Accounts and when to use them

| Who | Use for |
|---|---|
| Maha Al-Masri (manager) | Most of the demo: rooms, Top 3, voting, locking, accepting the event offer |
| Basel Saleh, Ana Haddad (members) | Casting the last vote; showing that members cannot lock or see who voted for what |
| Cida Nasser (member) | The member who has not answered yet in room 2 |
| Kanoon Fireside Grill (restaurant) | The confirmed reservation in its partner hub |
| Dice & Co. (activity) | Its published sessions; it is an option in room 4 |
| North Trails Guiding, Rami Odeh (guide) | Confirming the guide request for room 7 |
| Bright Day Events, Leen Barakat (organiser) | The offer waiting in room 8 |
| Adam Qasem (admin) | Partners, statistics with AI health, reports |

## The rooms (all Maha's)

| # | Room | Stage | Open |
|---|---|---|---|
| 1 | Weekend brunch with old classmates | New, 3 invitations pending | `/pages/invite/invite.html?room=1` |
| 2 | Friday dinner in Jabal Amman | Waiting for preferences (2 of 4 answered) | `/pages/room/room.html?room=2` |
| 3 | Team lunch downtown | AI-ranked Top 3 saved, voting not opened | `/pages/recommendations/recommendations.html?room=3` |
| 4 | Board-game night in Weibdeh | Voting open, Ana has voted | `/pages/vote/vote.html?room=4` |
| 5 | Basel's birthday dinner | Locked plan, reservation confirmed by Kanoon Fireside Grill | `/pages/final/final.html?room=5` |
| 6 | Games night after exams | Completed, with 4 photos in the album | Archive → the album |
| 7 | North Jordan day trip | Locked trip, guide request waiting for North Trails | `/pages/final/final.html?room=7` |
| 8 | Lina's graduation party | Event brief sent, Bright Day Events' 280 JD offer waiting | `/pages/room/room.html?room=8` |

Each room can be used once for the live steps (voting, confirming, accepting). To use it again, run `restore-demo.ps1`.

## The walkthrough

| Time | Who | Show | Backend point to say |
|---|---|---|---|
| 0:00 | Maha | **Dashboard** and **Rooms**: eight rooms, each with its next action | One room-actions rule decides the next step; the server's stage guard enforces it |
| 1:00 | Maha | **Room 1**, invite page: pending invitations | Matching waits for pending invitees (or "continue without them") |
| 2:00 | Maha → Cida | **Room 2**: progress 2 of 4 and the group limit. As Cida, open Preferences, type a wish such as "somewhere quiet, not too expensive" | **AI:** wish reading shows chips. The group limit and progress are C# |
| 3:30 | Maha | **Room 3**, Top 3: match scores, reasons, "Why these options", fairness | **AI:** the order and the points (`RankedBy = groq`). C# found the options, checked the AI's points and wrote the short reasons. The list is saved once. Then press *Open voting* |
| 5:00 | Basel | **Room 4**: vote. Then as Maha: vote, the result is revealed, lock the plan | Votes stay sealed until everyone has voted; only totals are shown, never who chose what |
| 6:30 | Maha → Kanoon | **Room 5**: final plan, share message, calendar file. Then the restaurant hub shows the confirmed reservation | Share text and .ics come from saved facts; requests move pending → confirmed in `RequestService` |
| 8:00 | Rami (guide) | Partner hub → Inquiries → room 7 → Start, then Confirm. Back as Maha, the final page shows the guide | The partner sees only their own requests |
| 9:00 | Maha | **Room 8**: offers board → accept Bright Day's 280 JD offer → final page with share message and all-day calendar | The total is calculated on the server; acceptance locks the room |
| 10:00 | Maha / Ana | **Room 6**: archive → album, photos, memory recap. As Ana, report one photo | **AI:** memory recap (names and place are filled in by C#) |
| 11:00 | Adam (admin) | **Reports**: open Ana's report and its triage suggestion. **Partners**: applications and subscriptions. **Statistics → AI health** | **AI:** report triage (a suggestion only). AI health shows fallbacks, backup-model use and the setup without the key. Admins cannot open rooms |

**Screens that show real AI:** Preferences wish chips (room 2), Top 3 order and match percentage (rooms 3 and 4), the
"Plan in a sentence" box on Create (try it live: "dinner in Amman next Friday"), the memory recap
(room 6), report triage (admin), and the listing draft in any partner hub.

**If an AI call is rate-limited** during the demo, the page still works with the rule or template
answer. Say so: this is the fallback design, and AI health counts it.

## Honest notes, if asked

- Rooms 3, 4 and 7 were ranked before the scoring changed (22 Dec 2026): there the AI gave the points and the order. Saved results never
  change, so they keep that explanation. In a **new** top 3, C# gives every point and the AI may only adjust how much each part counts.
- Room 6's dates were moved 10 days back in the database after it was locked, so the real rule
  "complete only after the day" could be passed. Everything else went through the normal API.
- Room 5's Top 3 used the rule fallback while the data was prepared (the AI was rate-limited). Rooms 3,
  4 and 7 were ranked by the AI.
- The restaurant and activity accounts are imported catalogue providers. Their owners set the demo
  password through the real Forgot-password email.
- Verified by an automated rehearsal on a separate copy (`GatherBatch13Rehearsal`), not by hand.
