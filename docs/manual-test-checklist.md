# Manual test checklist for Yasmeen

This is the only list to use. It keeps every earlier finding and replaces `regression-checklist.md`.
Updated 23 Dec 2026 for the final version. Automated runs have covered most of it, but **a row counts as verified only when you tick it**.

## Before you start

- **Order:** A, then B, then D (one full journey, about an hour), then C, then E. You can already do D on the final demo at `http://localhost:5300`.
- Test after the new version is merged into `finish/day-v2`, in Visual Studio at `http://localhost:5224`. Back up the database, then apply the migrations.
- Accounts: `docs/test-accounts.md` (private). Use one browser per role.
- Create your own room, named `Manual <time>`. **Rooms 20, 21 and 22 are for looking only: do not answer, vote, lock, invite or generate there.**
- Widths: 375, 768 and 1440 (browser tools, F12). Write failures in the tracker with steps, expected, actual and a screenshot.

## A. What you already tested

| ID | Result from the tracker | Do again? |
|---|---|---|
| X02 | Admin opens `/admin`, a normal user is blocked: **verified** | no |
| C02 | Pending invitation, manager waiting, joined member waiting, cancelling an invitation, open voting: passed | no |
| C02 | Completed voting status: **failed**, fixed since | **yes: A1** |
| C03 | Navigation at 375, 768 and 1440, and signed-out public pages: passed | no |
| C03 | Signed-in logo and a route that exists only in production: not verified | **A2**; the route only after deployment |
| C04 | Creating recommendations and starting the vote in Room 21: passed | no |
| X04, SYNC-02 | A pending invitee opening Recommendations, Combine, Preferences or Invitation management gets 404: passed. The API was checked only automatically | no |

| ☐ | # | Who, where | Do | Expected |
|---|---|---|---|---|
| ☐ | A1 | Dana, Omar and Sami, `/pages/rooms/rooms.html` and Dashboard | Look at Room 21 | Both pages say the vote is complete, never "waiting for votes" (SYNC-08) |
| ☐ | A2 | Any signed-in member, any page | Click the logo | The original animated homepage opens and you stay signed in (SYNC-05) |

## B. Earlier findings: check each fix once

| ☐ | Finding | Who, where | Expected |
|---|---|---|---|
| ☐ | SYNC-01 | Invited person, old link to a finished room | A friendly "no longer available" page |
| ☐ | SYNC-03 | Manager, room page with one pending person | Counts show joined people only |
| ☐ | SYNC-04 | – | Identity packages: settled by an audit, nothing to click |
| ☐ | SYNC-06 | Manager, `/pages/invite/invite.html?room=…`, cancel an invitation | A styled dialog with clear buttons |
| ☐ | SYNC-07 | Omar (member), Room 20, look only | No invite, cancel or remind buttons |
| ☐ | SYNC-09 | Admin, click through every menu item | Real data on every page. No button that only pretends to work |
| ☐ | BUG-01 | Manager, room where nobody marked the last day | The plan never falls on a day nobody chose |
| ☐ | BUG-02 | Member, Dashboard during a vote | The card shows the real count, not 0 of N |
| ☐ | BUG-03 | Manager, Dashboard, Rooms and the room page | The same next step on all three |
| ☐ | BUG-04 | Anyone, below 860 px | A menu or bottom bar is always there |
| ☐ | BUG-05 | Empty database, first start | The first admin exists ([fresh-install.md](fresh-install.md)) |
| ☐ | BUG-06 | Member, top 3 page | The badge says "Ranked by Gather’s rules" or "Ranked with AI help" |
| ☐ | BUG-07 | Member, top 3 page before it is ready | The heading says what everyone is waiting for |
| ☐ | BUG-08 | Admin Settings: turn off sign-ups, open Register signed out, turn it on again | The change really applies |
| ☐ | BUG-09 | Signed out, Home, New to town, partners | No test names |
| ☐ | BUG-10 | Rooms with one person, one vote, one photo | "1 person", not "1 people" |

### Findings from the homepage, preferences and top 3 review

| ☐ | Where | Expected |
|---|---|---|
| ☐ | Homepage, signed in | Dashboard and profile in the menu; Dashboard keeps its own menu; the homepage design is unchanged |
| ☐ | Homepage at three widths | "Skip the story", How it works and Features land in the right place; prices say "free for groups, partners pay" |
| ☐ | Create a room, last step at 375 | The buttons do not cover the content |
| ☐ | Preferences, step 4 | No area is chosen for you; every supported city works |
| ☐ | Preferences, leave halfway and return | Your draft is still there |
| ☐ | Preferences after submitting | A clear lock sign, everything read-only, your own saved distance shown (for example 12 km) |
| ☐ | Group summary (Combine) | No amounts of people who have not submitted; shared times apart from the planning dates; "No dietary requirements" when nobody has one; empty or different areas described honestly; no invented distance or travel time |
| ☐ | Top 3 while loading | The text is readable on yellow |
| ☐ | Top 3 cards | Each has its own day, time and price. **No percentage, no budget amount and no distance anywhere.** "Why these 3" gives facts |

## C. New since your last test

| ☐ | # | Who, where | Do | Expected |
|---|---|---|---|---|
| ☐ | C1 | Three members with budgets 60, 40 and 20 | Find the top 3 | Nothing above 20 JD, required fee included. The page never says "20" |
| ☐ | C2 | Partner hub, business details | Add a required fee per person | New top 3 prices include it |
| ☐ | C3 | Member, Preferences, step 4 | Choose 5 km and "Use my current location" | The text explains the straight line and the 1 km rounding. Places with a known location further away are left out |
| ☐ | C4 | Same step | Refuse the location | A friendly message; you can go on |
| ☐ | C5 | Admin Places, edit a place, price 0 | Save without and with "Entry is free" | Refused, then "Free entry" |
| ☐ | C6 | Manager, room in a vote with an option that is no longer available | Open the vote page | A notice and "Restart the vote"; the option cannot be chosen |
| ☐ | C7 | Everyone voted, the winner is available | Open the vote page | No restart button, only lock |
| ☐ | C8 | Event organiser, "Cities you serve" | Leave a city out, then send a brief from a room there | It does not arrive. After adding the city it does |
| ☐ | C9 | Upload a profile photo; look as a friend in the same room, then as a stranger | | The friend sees it, the stranger sees initials |
| ☐ | C10 | Manager, invite nine people by email within an hour | | The ninth shows "You’ve reached the invitation limit for now". The room link still works |
| ☐ | C11 | Admin Settings, block `/admin/api/` in the browser tools and reload | | "This page could not load", never an empty form |
| ☐ | C13 | Manager, locked restaurant plan, *Reserve* | Look for a date or time field | None. The locked day and time are shown with an explanation |
| ☐ | C14 | Manager, locked trip, ask a guide | Same | Same. The guide's request shows the same day and time |
| ☐ | C15 | Member leaves the vote page open; the manager restarts the vote because an option is gone; the member votes on the old page | | "The vote changed", nothing saved. The next click counts |
| ☐ | C16 | Register with a new email, then with one that has an account | Compare the pages | Exactly the same text. With the existing account, the owner gets a short email instead of a code (`App_Data/mail`) |
| ☐ | C17 | Labels on room cards, room page and partner hub | Read the white text on coral, green and purple | Easy to read, still Gather's colours |
| ☐ | C18 | Vote or top 3 page, turn the network off in the browser tools, reload | Turn it on, press "Try again" | A clear message, then the page |
| ☐ | C12 | Gallery, keyboard only | Tab to a photo, press Enter | It opens |
| ☐ | C19 | Member (not the manager), after the manager finds the top 3 | Open the bell | "Recommendations are ready", and it opens the right page |
| ☐ | C20 | Manager and member, room page and group summary | Look for amounts and for other people's answers | Only how many answered and whether a shared time exists. No amount, no diet, no list of choices |
| ☐ | C21 | Partner raises a menu price or fee after a top 3 is saved | Open the top 3 | The saved price stays, with today's price beside it |
| ☐ | C22 | The same, then the manager reserves that place although it is now above the lowest budget | | Refused with a clear message |
| ☐ | C23 | Manager, trip room; members choose north, central or south | Find the top 3 | Places in the chosen region come first |
| ☐ | C24 | Member prefers "Downtown" | Find the top 3 | A place in "Downtown Amman" counts as that area |
| ☐ | C25 | Restaurant, Menu | Add, rename and delete a category; mark a dish sold out; hide it | Every change is still there after reloading |
| ☐ | C26 | Each partner type | Open every tab, change one thing, reload | It is saved. No example data |
| ☐ | C27 | Event organiser, a brief | Send an offer, then a changed one | The manager sees the newest version only |
| ☐ | C28 | Manager, event in a city no organiser serves | Send the brief | "No available organiser serves …" |
| ☐ | C29 | Admin, Partners | Open an application, read the documents, reject with a reason; approve another | The applicant sees the reason; the approved one can continue |
| ☐ | C30 | More than two sign-ups with one address from one network within an hour | Register again | "Too many requests. Try again later." on the form |
| ☐ | C31 | New account, code page | Enter the code and the password. Try a short password first | The short one is refused; the right one signs you in, and it is the password for later |
| ☐ | C32 | Manager, locked plan with a request that has no answer | *Withdraw request*, first "Keep it", then really | Nothing changes, then "Request withdrawn". You can ask again. Members see no button |
| ☐ | C33 | Partner, Inquiries, *Decline* | Write a reason; do it once without one | The whole group reads the reason. Without one it says who declined |
| ☐ | C34 | Admin, Partners → Directory, *Review* | Suspend a partner with a reason, then restore | The listing leaves Gather and the owner reads the reason. After restoring, the owner publishes again |
| ☐ | C35 | Admin, the same window | Hide one dish | The owner sees "Hidden by Gather" with the reason and can press *Request a review* |
| ☐ | C36 | Member, top 3 | Read the reasons on each card | "A shared time was available…"; if a price changed, today's price beside the saved one |
| ☐ | C37 | Admin, after C35 | Open the partner again: "Review requested". Press *Restore* and write a reason | The dish is back, and the owner gets a notification with your reason |
| ☐ | C38 | New account, code page | The page also asks for your name | The name typed here is the one in your profile |
| ☐ | C39 | Manager, room page, *Schedule a meeting* | Past time; a link without https; then a good link. Edit it, then *Cancel meeting* | The first two are refused. Members see the time and *Join*, but no edit button. Cancelling asks first |
| ☐ | C40 | Profile → Settings | Turn on "Email me a weekly Gather summary", reload | It stays on. It is off for everyone at the start |
| ☐ | C41 | Admin settings, "Meetings and email" | Read both rows, save, reload | Jitsi says it is waiting for a protected server. Nothing else changed |

## D. One full journey (manager and two members)

| ☐ | Cycle | Do |
|---|---|---|
| ☐ | BC01 | Register, use the code from `App_Data/mail` together with your password, sign out and in, reset the password |
| ☐ | BC02 | Dashboard and Rooms agree. An empty account shows one start card |
| ☐ | BC03 | Create a room with "Describe your plan": the form is filled in, nothing is created yet |
| ☐ | BC04 | Invite by link and email. Decline once. "Continue without them" |
| ☐ | BC05 | Everyone answers, one with a wish (try Arabic). Chips show how it was understood |
| ☐ | BC06 | Manager finds the top 3. "Why these", one neutral sentence before the vote (manager only), badge. With fewer than three: "Ways to get unstuck" for the manager only |
| ☐ | BC07 | Vote in secret; totals appear only after the last vote. Make a tie and revote |
| ☐ | BC08 | Lock. Share message, WhatsApp, calendar file |
| ☐ | BC09 | Ask the restaurant or guide, withdraw, ask again; decline with a reason, ask again; confirm as the partner |
| ☐ | BC10 | Event room: brief, offer, new version, accept |
| ☐ | BC11 | Apply as a partner, approve as admin, activate the free month, publish |
| ☐ | BC12 | Messages both ways; the bell; "mark all as read" |
| ☐ | BC13 | Album: upload, tag, like, recap, report a photo. Archive |
| ☐ | BC14 | Admin: users, rooms, places, partners, reports with the AI suggestion, statistics, settings |
| ☐ | BC15 | Stranger opens a room address: 404. Member never sees manager buttons. Admin cannot join a room. `/admin` as a member: blocked |

## E. Everywhere

| ☐ | Check |
|---|---|
| ☐ | No sideways scrolling at 375, and the bottom bar marks the right tab |
| ☐ | Tab reaches every button, you can see where you are, Escape or Close shuts every dialog |
| ☐ | Archive and Messages without data show one clear button |
| ☐ | On a phone, open dialogs on the room page are above the bottom menu |
| ☐ | Describe-it search does not appear (Q10 stays off) |

## F. Cannot be tested yet, but required

| Feature | Task | What is missing |
|---|---|---|
| Real email | X05 | An SMTP account. Then: register, reset and invite with a real mailbox |
| Jitsi video call | X06 | A protected host. Then: two people in one call, a third without permission is refused, camera and microphone allowed and denied, phone and computer |
| Weekly digest by real email | X06 | Real email. Then: one approved mailbox gets one email a week; the links open Gather |
