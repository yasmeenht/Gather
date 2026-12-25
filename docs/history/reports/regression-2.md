# Browser regression 2 (C13, Batch 15)

22 Dec 2026. **Automated** Playwright run by Claude, not Yasmeen's own verification. Branch `claude/batch15` with Codex through `617bdc5`.

**Setup:** port 5315, a new database `GatherBatch15Test` (restored from the saved demo backup), its own `App_Data`, Microsoft Edge.
AI off for the cycles, on for the AI checks. The development database, the demo and Rooms 20–22 were not touched.

## Results by cycle

| Cycle | New or repeated here | Result |
|---|---|---|
| BC01–BC03 Accounts, dashboard, create | repeated | pass |
| BC04, BC05 Invitations, preferences | repeated; submitted answers refuse changes | pass |
| BC06 Top 3 | names, points and reasons identical before and after voting, revoting, locking and pressing generate again | pass |
| BC07 Voting | **new:** three-way tie; revote by the manager only; revote starts at zero and hidden; a losing option refused; second tie won by the better match; equal scores let the manager pick; no third round | pass |
| BC07 Secrecy | totals hidden until the last vote; a member receives only their own choice; names show who voted, never for what | pass |
| BC08 Final plan | locking refused during a tie; lock after a revote | pass after B12 |
| BC09 Restaurant | **new:** request from the final page, decline, ask again, confirm, notices to members | pass |
| BC09 Activity, guide | session seats, guide reply and confirmation | pass; H1 open |
| BC10 Events | brief, offer, old version refused, acceptance | pass |
| BC10 Completion | **new:** a room taken to "done" with the button, then archive and album | pass |
| BC11 New partner | **new:** register, apply, approve, subscribe, set up, publish, seen by visitors, unpublish, publish again. Refused without subscription, story, photos, hours or five dishes | pass after B13 |
| BC12 Messages, bell, dashboard | repeated, plus reservation answers and no old actions after completion | pass |
| BC13, BC14 Memories, admin | upload, report, moderation, suspend and restore | pass |
| BC15 Roles | repeated; another account cannot unpublish a listing | pass |

**Numbers:** 372 cycle checks passed. Four failed: two are H1 (below), two were bug B12, and those steps passed after the fix.
Page sweep at 375, 768 and 1440 px: no script errors, sideways scrolling or broken images. Unit tests: 435 passed, 3 skipped.

**How two cases were made possible (test database only):** match scores were set by hand to reach both second-tie rules, and one plan's
dates were moved to yesterday, because a plan can be completed only from its day onwards.

**Not covered:** a real phone, screen-reader software, browsers other than Edge, real email, two people acting in the same instant on SQL Server.

## Bugs fixed

| # | Sev. | Steps | Was | Fix |
|---|---|---|---|---|
| B12 | S2 | Win a vote for a place whose free time is midday, press "Lock the final plan" | The form always offered 20:00 on the room's first day, and the server refused it: "the full visit no longer fits everyone's hours" | The form starts from the saved day and time that fit everyone (`vote.js`) |
| B13 | S3 | New partner finishes the setup steps | Landed on Profile with no sign that the listing was still a draft | Opens the preview, where Publish is |
| B14 | S3 | "Why these" on an AI ranking | Said the AI only moved the maximums; showed notes such as "HTTP 429" to members | Says the AI gave the points; plain words instead of technical notes |
| B15 | S3 | Admin, AI health | Saved rankings and live failures could not be told apart | Separate sections for live answers, saved rankings and accuracy |

## Backend handoff for Codex

| # | Sev. | Steps | Expected | Actual | Where |
|---|---|---|---|---|---|
| H1 | S3 | Top 3, final plan or share text for a place with price 0 | Agreed wording (decision 6 in [master-plan-status.md](../planning/master-plan-status.md)) | "From 0 JD per person", "About 0 JD per person" | `RecommendationService`, `PlanBriefService` |
| H2 | S4 | `GET /api/rooms/{event room}/recommendations` | Normal wording | "This opens on Day 7." | `RecommendationService.cs:22`, `CandidateService.cs:74` |
| H3 | S4 | Complete a plan too early | "on or after the day" | "You can complete it after the day", although the day itself is allowed | `FinalPlanService.cs:163` |
| H4 | S3 | Room 3 of the demo data, ranked by the AI | The first option is not worse than the second | #1 shows 81%, #2 shows 82% | AI order and points can disagree. Expected to be solved by Codex's Batch 15 scoring |
| H5 | S4 | Wish preview: "somewhere quiet and not too expensive" | budget and setting | budget only in this run; both in the previous one | `WishReader`; one example, not a measurement |

R3–R8 in [review-claude-on-codex.md](../reviews/review-claude-on-codex.md) are also still open.
