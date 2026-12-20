# Gather — Uncommitted Changes Review

*12 Dec 2026 · branch `day5-codex` · last commit `4cc06e3 Day 8: real archive and gallery` (9 Dec)*
*Read-only review: nothing was committed, stashed, reverted or edited.*

**How to read this:** **Verified** means I checked it in the code or saw it in the running app. **Likely** means my best guess at *why* the change was made. I can't know the author's intent for sure.

---

## 1. Summary of the working tree

| | Count | Notes |
|---|---|---|
| Staged changes | **0** | Nothing is in the index. |
| Modified tracked files | **22** | **545 insertions, 408 deletions** (`git diff --stat`). The earlier figure of "545 lines across 22 files" is **still accurate**. |
| New app file | **1** | `wwwroot/assets/room-actions.js` (59 lines, not tracked yet) |
| Other untracked files | 4 | `docs/Gather-Master-Plan.html`, `docs/Gather-plan-Dec11-22.md`, `docs/request-statuses.jpg`, `homepage-backup-20261209-235742-966.cshtml.bak` (repo root) |
| Created by this audit | 1 folder | `docs/ui-audit-2026-12-12/` (these reports and the screenshots) |

- C# changes: 9 files, about 130 lines. Front-end (JS/CSS/Razor views): 13 files, about 415 lines.
- **The running app already uses these changes (verified).** The Recommendations page shows the new message *"Wait for pending invitations…"*, and the Rooms page uses `room-actions.js`. So Visual Studio was restarted after the C# edits. Everything I describe below is live in your dev environment.
- Git warns "LF will be replaced by CRLF" for 21 files. The edits were saved with Unix line endings. This doesn't hurt anything, but each diff may look bigger than the real change.

---

## 2. Feature-by-feature breakdown

The 22 files make up **7 groups**. Groups A–C are really **one feature** and depend on each other.

### A. "Pending invitations block matching and voting" (the main feature)

**Files:** `RecommendationService.cs`, `VotingService.cs`, `PreferenceService.cs`, `PreferenceDtos.cs`, `RoomService.cs` (Join/Accept/Invite/Revoke parts), `RoomQueryService.cs`, `RoomDtos.cs`, `combine.js`, `preferences.js` (one line: `pendingInvites`)

**What changed (verified):**
- **New rule:** while anyone in the room still has status `invited`, Gather won't find the top 3 and the manager can't open voting. Before, Gather only waited for people who had already *joined*. Someone invited but not yet joined was ignored.
  - `RecommendationService.WaitingReasonAsync` returns *"Wait for pending invitations to be accepted or declined…"* or *"Waiting for everyone's preferences."*
  - `VotingService.OpenVoteAsync` refuses with *"Wait for invited members to accept or decline before opening voting."*
- **Late joiners in the "recs" stage:** an invitee can now accept even after the top 3 exist (`RoomService.JoinAsync/AcceptAsync`). They can submit preferences **once** (`PreferenceService`: `recs` is now an open stage, but only for someone who hasn't submitted yet).
- **"Stale" top 3:** the new `NeedsRefreshAsync` checks whether any member submitted preferences *after* the saved top 3 were made. If so:
  - the room payload gets `recommendationsNeedRefresh: true`
  - the Recommendations API returns an empty list with *"Open the room to refresh…"*
  - voting is blocked until the top 3 are regenerated
  - a normal (non-manager) "find matches" call now regenerates instead of returning the old rows.
- **`PreferenceProgressDto`** gets a `PendingInvites` count, which `preferences.js` uses to decide whether "everyone is done".
- **Concurrency:** `db.Entry(room).Property(r => r.Stage).IsModified = true` was added in Join/Accept/Invite/Reinvite/Revoke. *Likely why:* it forces the room's `row_version` to change whenever membership changes. Then a top-3 generation that is running at the same moment fails its existing row-version check with "The room changed…" instead of saving a stale result. I verified that `GenerateAsync` compares `RowVersion`.
- **Voting lock:** `OpenVoteAsync` now takes an `UPDLOCK` on the room row *before* its checks, the same pattern as recommendations. Before, it relied on the row-version check at save time.
- **Combine page:** when invitations are pending it shows *"Waiting for invitation responses"*.

**Why (likely):** so a group can't pick and vote on a plan while friends it invited haven't answered, and so a late joiner's preferences actually count.

**Status:** **Mostly complete on the backend. The UI around it is unfinished** (see section 3: dashboard mismatch, misleading recommendations screen, and nothing that resolves an invite that is never answered).

**Risks:**
- ⚠ **Existing rooms change behaviour.** Rooms already in `recs` that still have pending invites (for example room 15 "test2") now show **no** recommendations. I saw this in the browser: the Recommendations page shows the big heading *"Let's open up the options."*, then the waiting sentence and an *Adjust preferences* button. The heading and button don't fit that situation.
- ⚠ **One silent invitee blocks the whole group.** The only way out is for the manager to cancel the invite (group D adds that button). Nothing explains this on the room page.
- `GetAsync` checks `!access.IsGuest` twice. This is harmless but redundant.
- The *"Open the room to refresh the top 3"* wording is inaccurate. Opening the room doesn't refresh anything. The member has to click *Find the top 3*.

### B. Shared "next action" logic — `room-actions.js` (new file)

**Files:** `wwwroot/assets/room-actions.js` (new), `room.js` (−62 lines of its own status function), `rooms.js`, `Views/Rooms/Details.cshtml`, `Views/Rooms/Index.cshtml`

**What it does (verified):** it exposes `window.GatherRoomActions` with two functions:
- `status(room)` returns *{text, cta, to, cls}*, the one "next step" for the current user. It is now aware of: suspended rooms, *invitation awaiting your response*, event rooms, the host with no invitees, *add your preferences*, **N pending invitations** (host goes to *Manage invitations*), *waiting for preferences*, `recommendationsNeedRefresh`, voting (uses `member.voted`, which is more reliable than the old `room.votes`), final, and done.
- `destination(route)` turns `"prefs/14"` into `/pages/preferences/preferences.html?room=14`.

Before this, `room.js` and `rooms.js` each had their own copy-pasted `getRoomStatus` with slightly different rules. Now both pages share one.

**Other edits that come with it:**
- `rooms.js`: each room card was one big `<a>`. It is now an `<article>` with a link on the title and a real link on the button. This fixes nested links and works better for keyboards. Side effect: the room titles now render **underlined** (visible in the screenshots), and the card's empty space is no longer clickable.
- `rooms.js` "Needs you" filter: now also includes *View invitation*, *Find the top 3*, *Manage invitations* and *Event offers*.
- `room.js`: hides the CTA when the next action would just reload the same room page (`showNextLink`).
- Both pages end with `if (window.GatherRoomActions) initializePage(); else import('/assets/room-actions.js').then(initializePage);`. The comment says it is there because *"a running development server may still have the previous view markup"*. **This is a temporary workaround for Hot Reload**, not production code. Once the `.cshtml` `<script>` tags are live (they are now), the fallback isn't needed. It also loads a classic script as an ES module. That happens to work, but it's fragile.
- The new `<script>` lines in both `.cshtml` files have lost their indentation. Cosmetic only.

**Status:** **Partially complete.** ⚠ **`dashboard.js` was not switched over.** It still has its own old `getRoomStatus`. I saw this in the browser with the same account at the same moment:

| Room | Dashboard says | Rooms page says |
|---|---|---|
| test2 (r15) | "Recommendations ready → **See top 3**" | "3 pending invitations → **Manage invitations**" |
| Weekend with the crew (r16) | "1 of 2 joined → Invite members" | "Add your preferences · 0 of 1 submitted" |

The dashboard sends people to an empty Recommendations page.

### C. Room page: real "Remind" button + preference card

**Files:** `RoomsApiController.cs` (new `POST /api/rooms/{id}/members/{memberId}/remind`), `RoomService.RemindAsync`, `RoomQueryService.cs` + `RoomDtos.cs` (`MembershipId`, sent **only to the manager**), `room.js`, `room.css`

**What changed (verified):**
- The *Remind* button used to show a *"Coming soon"* toast (prototype). It now creates a bell notification (`Kind = "nudge"`):
  - *"Respond to your Gather invitation"* for someone who was invited
  - *"Add your Gather preferences"* for someone who joined but hasn't submitted.
- Server checks: manager only, room active, stage setup/prefs/recs, target is a real active user (not an email-only invite), not yourself, and still waiting. Duplicates are blocked while an identical reminder is **unread** (409 *"already has an unread reminder"*). An `UPDLOCK` stops double clicks from creating two reminders.
- The button only shows for the manager, only for `u…` members (real accounts), and is disabled while sending. Then it shows *Sent*.
- The preference card now counts **joined** members only (*"0 of 1 submitted · 3 awaiting invitation response"*) and labels people *Preferences pending* or *Invitation pending*. The new CSS puts the member grid in 2 columns, or 1 below 640px.

**Status:** **Complete and looks solid.** I saw it render correctly at 375/768/1440. I did **not** click Remind, because that would write a notification to your database.
**Small notes:** email-only invitees can't be reminded, and the UI explains nothing about it. The *"0 of 1 submitted"* next to *"4 members"* reads oddly (see UI audit).

### D. Invite page: "Cancel invite"

**Files:** `invite.js` (+21 lines)

**What changed (verified):** for the manager, each pending member gets a *Cancel invite* chip. It calls the existing `/revoke` endpoint, reloads, and announces "Invitation cancelled." It uses `membershipId` from group C.
**Why (likely):** this is the escape hatch for group A's "invites block matching" rule.
**Status:** **Works functionally. The layout is unpolished.** At 375px the chip wraps onto its own line under the name (screenshot `A-manager__invite-setup-r16__375.jpg`). There's no confirmation step. One tap cancels the invite.

### E. Preferences page: real calendar dates + removal of the fake "Gather AI" step

**Files:** `preferences.js` (+130 / −234), `PreferenceService.cs` (date keys), `PreferenceDtos.cs` (comment)

**What changed (verified):**
1. **Availability keys** changed from "day of the month" (`"9"`) to full ISO dates (`"2026-12-09"`) on both server and client. Before, a room that spanned two months mixed up days. For example, 30 Nov and 30 Dec were both `"30"`. `readAvailability()` converts old day-number drafts using the room's start month.
2. **Month navigation:** prev/next buttons appear when the room's dates cross a month boundary. Days outside the room's dates are disabled. Validation blocks continuing if any selected day is outside the window.
3. **Hard-coded fallbacks removed** (`new Date(2026, 9, 1)`, `start = 8`, `ending = 11`).
4. **Step 5 rewritten:** the old *"Anything else? · Gather AI · what Gather understood"* step is **gone**. It was a client-side regex "AI" (`parseText`, `applySentenceLimits`, example sentence, coloured constraint chips) that only looked like AI. It also silently changed your budget and hours from the sentence. It is replaced by a simple *"What matters most this time?"* textarea (the `wish` field). The real server-side `WishReader` (AI #1) reads that field.
5. **Saving:** moving to the next step now *waits* for the draft to save. Buttons are disabled meanwhile, and you can't advance if saving failed. Before, it saved without waiting. After a successful save, any edits typed *during* the save stay buffered.
6. Uses `progress.pendingInvites` (group A).

**Status:** **Complete and a clear improvement.** The fake-AI removal is honest and good for the demo.
**Risks / leftovers:**
- `details` (`preference.text`) and `limits` (`preference.cons`) are still sent to the server. There's no UI for them any more, so an old saved `cons` list keeps being re-sent and can't be edited or removed. Decide whether to stop sending them or clear them.
- `wishFocus` is no longer read back on the client. This is fine if nothing displays it.
- **Test:** a room whose dates span two months, and an old draft saved before this change.

### F. Small independent fixes

| File | Change | Why (likely) | Status |
|---|---|---|---|
| `create.js` | End date now defaults to **start + 7 days** instead of the same day. It remembers whether you picked a custom end date and keeps the end ≥ start. | A one-day window gave the matcher almost nothing to work with. | Complete. Minor: the type-`other` exception applies only at load, not when the start date changes. |
| `gallery.js` + `MemoriesController.cs` | `NoStore` cache header and reload on back/forward cache restore. | After you sign out in another tab, pressing Back showed a cached private gallery. | Complete, low risk. |
| `rooms.js` / `rooms.css` | Notification modal gets proper grid layout, a 40px close button, and a **real focus trap** (Tab/Shift+Tab cycle) instead of "Tab always jumps to the first button". | Accessibility + mobile layout. | Complete. |
| `room.js` | Progress % uses joined members. Ignores clicks on disabled buttons. | Follows from group A. | Complete. |

### G. Homepage hero swap + AI config (need your decision)

**`Views/Home/Index.cshtml` (+154 / −26):** the **"cine"** hero (three friends, scroll scenes, *Skip story* button, uses `home-cine.css/js`, `home-scenes.js`, `crew.js`) is replaced by the older **"story"** hero (*"six friends · four opinions"*, phone with a group chat, polaroids, uses `home-story.js`). The untracked `homepage-backup-20261209-235742-966.cshtml.bak` (3.4 KB) is the *cine* version, so someone backed it up before switching back.
- *Likely why:* to return to the story hero from your original static site.
- **Leftovers:** `home-cine.css`, `home-cine.js`, `home-scenes.js` and `crew.js` are still tracked but no longer loaded by the homepage. The story hero also hot-links Unsplash images.
- **Problems seen in the browser:** at 1440px the *"scroll to watch it unfold"* pill overlaps the *"Your first 2 Gathers are free"* line. The *"2 free Gathers"* claim contradicts Register (*"free… as many outings as you like"*) and Pricing (*"Unlimited Gathers"*).
- **This is a product/design decision, not a bug fix.** Commit it separately.

**`appsettings.Development.json`:** adds `"Ai": { "UseFake": true }`. With it, `AiRanker` uses `FakeAiRanker` and `WishReader` returns nothing. **No real AI runs in development.** *Likely why:* to avoid Groq calls or costs while testing. ⚠ If this is committed, anyone who clones the project gets fake AI in Development without noticing. The plan says the AI is "invisible in the demo" already, and this makes it more so. No secrets are in this file (checked). The connection string is LocalDB with Windows auth.

---

## 3. Unfinished or potentially problematic implementations

| # | Issue | Severity | Group |
|---|---|---|---|
| 1 | **Dashboard still uses its own old status logic.** It disagrees with Rooms/Room and sends users to "See top 3" on rooms that now show nothing. | **High** | B |
| 2 | **Existing `recs` rooms with pending invites lost their visible top 3.** The Recommendations page then shows a mismatched heading and an *Adjust preferences* button instead of *Manage invitations*. | **High** | A |
| 3 | **An invite that is never answered blocks the group.** No expiry, no hint on the room page, and the only fix (*Cancel invite*) lives on the Invite page. | Medium | A/D |
| 4 | `import('/assets/room-actions.js')` fallback is a dev Hot Reload workaround (rooms.js, room.js). | Low | B |
| 5 | `Ai:UseFake = true` in a committed config file. | Medium (decision) | G |
| 6 | Homepage hero reverted. Old cine assets and a `.bak` file are left behind. The "2 free Gathers" copy contradicts the rest of the site. | Medium (decision) | G |
| 7 | `details`/`limits` still sent from preferences with no UI, so stale limits can't be removed. | Low | E |
| 8 | *Cancel invite* has no confirmation and wraps badly on mobile. | Low | D |
| 9 | Underlined room titles on the Rooms page, a side effect of the new `<a>` in `<h3>`. | Low (visual) | B |
| 10 | "Open the room to refresh the top 3" wording is wrong. | Low | A |
| 10b | `room-actions.js` checks "not joined" **before** the stage, so a pending invite to a **completed** room (r13, account B) still shows *"Invitation awaiting your response → View invitation"*, and the invite page says *"Your next Gather"*. Seen in browser. | Low–Medium | B |
| 10c | **(Round 2, seen in browser)** The dashboard vote card always says *"Your vote is needed · 0/N voted"*, even after voting. This bug is **older** than this diff: `RoomQueryService` has always sent `Votes: {}` since Day 2, and `dashboard.js` counts it. The new `room-actions.js` already counts `member.voted` correctly, so **finishing group B fixes it**. | **High** | B |
| 11 | No automated tests cover the new rules (pending-invite block, refresh, remind duplicate, one-time late submit). | Medium | A/C |

### Found in round 2, outside this diff (committed code)

These are not caused by the uncommitted changes. They are listed so they don't get mixed into these commits.

- **F1. Activity session dates.** `RuleScorer.InDates` checks only the room's date range, not members' free days. `FinalPlanService.LockAsync` replaces the manager's chosen date and time with the session's. Result: room 18's final plan is on a day nobody picked. **High.**
- **F6. Admin settings not enforced.** Maintenance mode, sign-ups, email verification, max participants, Zoom, sealed voting and appearance are saved but never read. **High.**
- **Partner "Apply with another business".** The button is shown after approval, but the server rejects the second application. **Low.**

Not found: no secrets, no `console.log` debugging left in, no TODOs added, no database migrations (none are needed: every change uses existing columns).

---

## 4. Recommended testing checklist (before committing)

Use test accounts A (manager) and B/C (invitees). Every item below is something I **did not** run, because each one writes to the database.

**Pending invitations (A)**
- [ ] A creates a room and invites B. A submits preferences. Combine shows *"Waiting for invitation responses"* and the API refuses to generate.
- [ ] B declines (or A cancels B's invite). Combine now finds the top 3.
- [ ] B accepts instead. B must submit preferences before matching runs.
- [ ] Room in `recs`: A invites C, then C accepts. C can submit preferences **once**. A second submit is refused.
- [ ] After C submits: Rooms shows *"Everyone has submitted → Find the top 3"* and the top 3 regenerate. *Open voting* is refused until they do.
- [ ] Open voting with a pending invite: you get the clear error message.
- [ ] Two browser tabs: B accepts while A clicks *Find the top 3*. Expect a "room changed" message, not a crash.
- [ ] Event room (`other` type): none of the above blocks it.

**Next action consistency (B)**
- [ ] For each room stage, compare **Dashboard / Rooms / Room**. They should say the same thing. *(Fails today: dashboard.)*
- [ ] The Rooms "Needs you" filter lists the expected rooms.
- [ ] Keyboard: Tab through a Rooms card. Title link and button are separate stops, with no nested links.

**Remind (C)**
- [ ] Manager reminds an invitee, and the invitee's bell shows *"Respond to your Gather invitation"*.
- [ ] Remind a joined member without preferences, and they get *"Add your Gather preferences"*.
- [ ] Click Remind twice fast: only one notification, and the second shows "already has an unread reminder".
- [ ] A non-manager never sees Remind. The API returns 403 for them.

**Invite page (D):** cancel a pending invite. The list updates, and the room's "awaiting" count drops.

**Preferences (E)**
- [ ] A room spanning **30 Nov – 3 Dec**: month buttons appear, days outside the window are disabled, the saved dates come back correctly after a reload.
- [ ] Existing draft from before the change still loads (day numbers convert).
- [ ] Turn the network off mid-step: you can't advance, a toast shows, nothing is lost.
- [ ] Step 5 wish text saves, and the Review step shows it.

**Small fixes (F):** create's default end date is +7 and respects a custom end date · Back button after sign-out on the gallery reloads to login · Tab focus stays inside the notification modal.

**Then:** build in Visual Studio (no warnings added), restart, and repeat one full journey at 375px.

---

## 5. Proposed commit structure

Commit in this order. Groups A+B+C+D depend on each other: B's labels use A's fields, D needs C's `membershipId`, and C's card text assumes A's rules. They can be split into separate commits but should land together.

| # | Files | Suggested message |
|---|---|---|
| 1 | `create.js` | `Create: default the end date to a week after the start` |
| 2 | `gallery.js`, `MemoriesController.cs` | `Gallery: never show a cached gallery after sign-out` |
| 3 | `rooms.css`, the notification-modal part of `rooms.js` | `Rooms: notification modal layout and focus trap` *(needs `git add -p` to separate it from commit 6. If that's too fiddly, merge it into 6.)* |
| 4 | `preferences.js` (date/calendar/step-5/saving parts), `PreferenceService.cs` (date key line), `PreferenceDtos.cs` (comment) | `Preferences: real calendar dates across months; replace fake AI step with a priority note` |
| 5 | `RecommendationService.cs`, `VotingService.cs`, `PreferenceService.cs` (OpenStages, pendingInvites), `PreferenceDtos.cs` (`PendingInvites`), `RoomService.cs` (join/accept/invite/revoke), `RoomQueryService.cs` + `RoomDtos.cs` (`RecommendationsNeedRefresh`), `combine.js` | `Rooms: wait for pending invitations before matching and voting; refresh the top 3 after late preferences` |
| 6 | `room-actions.js`, `room.js`, `rooms.js`, both `.cshtml`, **+ `dashboard.js` once it is switched over** | `Rooms: one shared next-action for room, rooms list and dashboard` |
| 7 | `RoomsApiController.cs`, `RoomService.RemindAsync`, `MembershipId` in DTO/query, `room.js`/`room.css` reminder parts, `invite.js` | `Rooms: real reminders and cancel-invite for managers` |
| 8 | `Views/Home/Index.cshtml` (+ delete the `.bak` and decide on the cine assets) | `Home: return to the story hero` *(only if you approve it)* |
| — | `appsettings.Development.json` | **Don't commit as-is.** Either leave it local or move `UseFake` to user-secrets / `appsettings.Development.local.json`. |
| — | `docs/Gather-Master-Plan.html`, `docs/Gather-plan-Dec11-22.md`, `docs/request-statuses.jpg`, `docs/ui-audit-2026-12-12/` | `Docs: Dec 11–22 plan and UI audit` (optional, your call) |

Commits 4, 5 and 6 each touch `preferences.js`, `PreferenceService.cs` or `room.js` for two purposes. Splitting them needs `git add -p`. If that's too much effort, **merge 5+6+7 into one commit**: `Rooms: invitations gate matching, shared next action, reminders and cancel-invite`.

**Recommendation per group:**
- A, C, E, F: **keep.**
- B: **complete first** (move the dashboard onto `room-actions.js`, drop the `import()` fallback), then keep.
- D: **keep**, and polish the mobile layout later.
- G homepage: **your decision.**
- G config: **keep it local, don't commit it.**

Nothing needs to be discarded.

---

## 6. Decisions that need your approval

1. **Product rule:** should a pending invitation really block matching and voting? Alternatives: block only for N days, or let the manager "continue without them". This rule is why existing rooms like *test2* currently show no top 3.
2. **Homepage:** keep the reverted *story* hero, or go back to the *cine* hero? Then delete the unused one's files and the `.bak`.
3. **Fake AI in Development:** keep `UseFake: true` local only (recommended), or commit it?
4. **Finish group B before committing:** may I switch `dashboard.js` to `room-actions.js` and remove the Hot Reload `import()` fallback?
5. **Commit granularity:** 7–8 small commits with `git add -p`, or one combined "Rooms" commit for groups A–D?
6. **Preferences leftovers:** stop sending `details`/`limits`, or keep them for compatibility?

**New after round 2:**

7. **Real AI test.** May I test the Groq ranker? This needs two things from you:
   - **Start the app with fake AI off.** In Visual Studio, set `Ai:UseFake` to `false` in `appsettings.Development.json` (or add the environment variable `Ai__UseFake=false` to the launch profile), then restart with F5.
   - **Your OK to send the audit rooms' preference data to Groq**, an external service.

   I would then regenerate a new audit room's top 3 and compare it with the fake ranker's output.
8. **Activity date bug (F1).** Fix it now, as a separate commit before the Day 5 work, or log it for later? It also decides which date wins when a session date differs from the manager's chosen date.
9. **Admin settings (F6).** Wire the 9 dead settings, or hide them / mark them "not active yet" for the demo?
10. **Test data cleanup.** Keep the round-2 audit data until you have reviewed the reports? It is listed in the audit report, section 8. Then I can give you a cleanup SQL script for you to run, or you can restore a backup.
