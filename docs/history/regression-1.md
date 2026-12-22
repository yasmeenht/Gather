# Browser regression 1 (C13)

22 Dec 2026, Batch 14. **Automated** Playwright run by Claude. This is not Yasmeen's own verification, which still has to happen
with [regression-checklist.md](regression-checklist.md).

**Setup:** branch `claude/batch14`, port 5311, database `GatherBatch14Test` (a separate copy of the demo data), its own `App_Data`,
Microsoft Edge. AI was off for the main run and on for a short spot check. The development database, the demo and Rooms 20–22 were not touched.

## Results by cycle

| Cycle | Checked in the browser | Result |
|---|---|---|
| BC01 Accounts | register, wrong and right code, unverified sign-in, lockout, reset link (once only), same answer for unknown email | pass |
| BC02 Dashboard, profile | sections and counts, next action, Coming up, photo count, profile edit | pass after B1, B2 |
| BC03 Create | name and city required, double click makes one room, draft kept | pass after B3 |
| BC04 Invitations | invite, duplicate refused, accept, decline, reminder, second reminder refused | pass |
| BC05 Preferences | five steps by tapping at 375, submit through the page, locked afterwards | pass |
| BC06 Top 3 | refused before everyone answers, saved once, manager-only fairness | pass |
| BC07 Voting | restaurant and activity; second vote ignored; totals hidden until the last vote | pass |
| BC08 Final plan | lock by button, map link, calendar, a second lock changes nothing, not complete before the day | pass |
| BC09 Reservations | activity session (one request on double click, seats 0 → 3), guide trip | pass after B4; H1 open |
| BC10 Events | member cannot accept, old version refused, accept, second accept refused | pass |
| BC11 Partners | missing documents, reject with reason, reapply, approve, free month, publish refused while incomplete | pass after B5 |
| BC12 Messages, bell | invitation, vote, lock, confirmation, reply and partner notices; mark all read; HTML shown as text | pass |
| BC13 Memories | upload, caption as text, report twice makes one report, cannot delete another's photo | pass |
| BC14 Admin | review a report, search, suspend and restore a user and a room, all eight pages | pass after B6, B7 |
| BC15 Roles | outsider 404, member 403, admin cannot join, signed-out visitor sent to sign in | pass |

**Layout:** 141 page views (47 pages at 375, 768 and 1440) before the last fixes, repeated after them: no sideways scrolling, script errors or broken images.

**Not covered in this batch:** a completed room was not created from start to finish, because a plan can be completed only after its day (the prepared
Room 6 was used); a full successful publish of a new partner listing; reserving a restaurant table through the page (Room 5 was already confirmed);
a tie and revote; a real phone; screen-reader software; other browsers.

## Bugs fixed

| # | Sev. | Steps | Expected | Was | Fix |
|---|---|---|---|---|---|
| B1 | S3 | Dashboard with a completed Gather that has photos | the number of photos | always "0 photos" | `dashboard.js` reads the count from the albums |
| B2 | S3 | Two or more locked plans | the soonest under Coming up | the first in the list | sorted by date |
| B3 | S3 | New Gather, press Next at once | "give it a name" | a prefilled "Weekend with the crew" created rooms by that name | empty field with an example |
| B4 | S2 | Guide confirms; open the final plan | the guide's name | "Compare local guides for your trip" | names the guide and says asked or confirmed |
| B5 | S4 | Open a rejected application | a neutral line | "sit tight" beside REJECTED | "a note for you" |
| B6 | S4 | Admin menu | an icon beside Partners | empty space | icon added |
| B7 | S3 | Statistics → AI health | "50%" | "50", which reads as 50 rooms | percent sign shown; plan names in words |
| B8 | S3 | Final plan, map card | no invented facts | a drawn START point and route | "Illustration only", with a link to the real map |
| B9 | S3 | Invite page | a working link | an invented `gather.app/join/…` address | removed |
| B10 | S4 | Rooms without an area; event room without an offer | clean layout | empty chips, half-empty page | fixed |
| B11 | S3 | Keyboard or screen reader | names and a main heading | unnamed photo buttons, no first-level heading | added |

## For the backend (Codex)

| # | Sev. | Steps | Expected | Actual | Where |
|---|---|---|---|---|---|
| H1 | S3 | Room 7, or any trip to a place whose `price_from` is 0 → Top 3, final plan, share text | "Free entry", or "Price unavailable" if 0 means unknown | "From 0 JD per person", "About 0 JD per person" | `RecommendationService.cs:366`, `PlanBriefService.cs:113` |
| H2 | S4 | `GET /api/rooms/8/recommendations` (event room) | normal wording | "Event offers come from partners. This opens on Day 7." | `RecommendationService.cs:22`, also in `CandidateService.FunnelAsync` |

**H1 handoff:** first decide what 0 means in `places.price_from`. Then use one shared function for the text in both files, and add a test for null, 0 and a positive
price. The page prints the server's text, so no frontend change is needed.

Four earlier test failures were wrong expectations, not defects: the confirmation box has its own button, a second "lock" answers 204 but changes nothing,
report reasons come from a fixed list, and restaurants must send a price range. Each was checked against the code before the test was changed.

## Files waiting for approval

> **Deleted in Batch 16** (`17f06dd`) with Yasmeen's approval. They stay in Git history.

Not used by any page.

| File in `wwwroot/` | What it holds |
|---|---|
| `pages/home/home-cine.css`, `home-cine.js`, `home-scenes.js` | An earlier animated homepage (decision D2) |
| `archive.json`, `profile.json`, `rooms.json` | Made-up sample albums, profile and rooms. Anyone can open them by address. `rooms.json` is still mentioned in three C# comments |
| `assets/rooms-store.js` | The old store that read those samples |

Keep: `assets/describe-search.js` (Q10, switched off), `design-data.json` (in use), `assets/img/providers/photo-sources.json` (photo credits).
