# C13 / C14 browser regression checklist

> **Replaced** by [manual-test-checklist.md](../manual-test-checklist.md), which contains every row below. Kept as history.

Run this in the running app (Visual Studio, LocalDB) at **1440, 768 and 375** wide. Use the accounts
in `docs/test-accounts.md` (never paste passwords into reports). You may create a fresh test room
called `Regression <time>`. **Do not change Rooms 20, 21 and 22.**

For each bug, write it in `docs/regression-1.md` and in the tracker's Bugs section with:
- steps
- expected result
- actual result
- severity S1–S4
- owner (Claude: pages and AI wording; Codex: backend, security, partner and admin APIs)
- screenshot name (`role__page__width.jpg`)

## 1. Full journey (manager A, members B and C)
- [ ] Create a room. Try "Describe your plan" (C07): the form is prefilled and the room is not created yet.
- [ ] Invite by link and by email. Mail appears in `App_Data/mail` in Development.
- [ ] B and C join. Member counts show joined people only.
- [ ] Preferences for all three:
  - wish preview chips on the review step (Q1)
  - submit confirmation
  - answers read-only afterwards
- [ ] Waiting states (Combine and Top 3) use the state card, and the right button shows for manager vs member (C12).
- [ ] Manager: Find the top 3 (AI on).
  - Check the "Why these options" panel, the fairness panel (Q4, manager only) and the honest ranking badge.
- [ ] Fewer than 3 options: the manager sees "Ways to get unstuck"; members don't.
- [ ] Vote:
  - chips show initials and full names (Q12)
  - counts say "Hidden until everyone votes"
  - 2 options are centred
  - after a tie, the comparison table appears
- [ ] Lock the final plan: brief, share message (Copy, WhatsApp), calendar file opens in a calendar app.
- [ ] Request to a partner, the partner replies, and messages show readable dates and "1 person" (X12).
- [ ] Notifications: unread ones show "New" and a time. Mark all as read works.
- [ ] Album: upload a photo, see the recap story (Q3). Archive shows no empty quotes (X09).

## 2. Role checks
- [ ] An outsider opening a room URL gets 404.
- [ ] A member never sees manager buttons (revote, lock, invite more, fairness, compromise).
- [ ] An admin can't join or act in rooms. Admin pages load. A non-admin gets 403 on `/admin`.
- [ ] Admin: Statistics AI health card; report triage line "AI suggestion · You decide" (none with AI off).
- [ ] Partner workspace: listing draft limit message, opening-hours gate, own data only.
- [ ] `POST /api/ai/describe-search` answers 404 (Q10 deferred), and Town has no search box.

## 3. Public pages and mobile (C12, Q5, X09)
- [ ] Homepage 1440: the "scroll to watch it unfold" pill no longer covers the "Free for groups" note.
  - "Skip the story" is bottom right and lands on How it works.
- [ ] Homepage 375: Skip is hidden at first, appears once the story starts, and lands on How it works.
- [ ] The nav links How it works and Features land on their sections (not the hero).
- [ ] Pricing wording: "free for groups, partners pay" everywhere (D7).
- [ ] Dashboard:
  - the most urgent room is a large "do this now" card
  - an account with no rooms shows one start card and no duplicate New Gather in the welcome row
  - the greeting matches the time of day
- [ ] Archive and Messages with no data show the state card with one button.
- [ ] Profile 375: tabs scroll sideways and Settings is reachable. Counts read Gathers, people you plan with, saved places, photos.
- [ ] No page scrolls sideways at 375. The bottom tab bar highlights the right tab.
- [ ] Keyboard: Tab reaches every button, focus is visible, and dialogs close with their labelled Close button.

## 4. After fixes (C14)
- [ ] Re-run only the failed rows, note the fix commit next to each bug, and mark it *Awaiting retest*.
- [ ] Only a passed manual retest moves a task to Verified.
