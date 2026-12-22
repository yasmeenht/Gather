# Master Plan V2: where every task stands

22 Dec 2026 after Batch 18, branch `claude/batch15` (includes Codex through `14684a9`). **This page is the maintained tracker.** It does not change
`Gather-Master-Plan-V2.html` or the progress saved in your browser.

**How to read it**

- **Code**: done, partial, not started, or off (built but switched off).
- **Automated**: *unit* = xUnit tests, *browser* = Playwright script on a separate database. "–" = none.
- **Yasmeen**: only results written into the tracker file. Progress ticked in your own browser is stored there and
  cannot be read from here, so a "–" may be out of date. Automated results never count as personal verification.

## Summary: the 49 tasks

The 49 are C01–C17, X01–X19 and Q1–Q13. AU1–AU3 (finished audits), M01–M03 (yours) and Q14 (deployment) are listed below but not counted.

| | Count | Share | Tasks |
|---|---|---|---|
| **Implementation** done | 43 of 49 | 88% | |
| partly done | 4 | 8% | X06, X16, X17, Q11 |
| prepared only | 1 | 2% | C17 |
| built, off by decision | 1 | 2% | Q10 |
| **Automated checks** exist and pass | 43 of 49 | 88% | X10 only with simulated answers; X06, X16, X17 and Q11 for the finished part |
| not applicable (Git, reviews, documents) | 6 | 12% | C01, C11, C17, X13, X18, X19 |
| **Yasmeen** verified completely | 1 of 49 | 2% | X02 |
| tested in part | 4 | 8% | C02, C03, C04, X04 |
| not recorded | 44 | 90% | Use [manual-test-checklist.md](manual-test-checklist.md) |

"Done" means the code exists and its checks pass. It does not mean free of defects: open ones are under X17.

**Required and still open:** real SMTP delivery (X05), Zoom meetings (X06), weekly digest (X06).

## Planned tasks

| Task | What | Code | Automated | Yasmeen | Still open |
|---|---|---|---|---|---|
| AU1–AU3 | Three original audits | done | – | – | |
| M01 | Run the app, take the decisions | yours | – | – | Decisions below |
| C01 | Safety commit, branches | done | – | – | |
| X01 | Baseline | done | unit | – | |
| C02 | Dashboard, waiting states, invitations | done | unit, browser | **partly passed**; completed-vote status failed, since fixed | Your retest (SYNC-06, 07, 08) |
| X02 | Admin bootstrap (G-01) | done | unit | **verified** | |
| X03 | Sessions only on free days | done | unit, browser | – | |
| C03 | Mobile navigation | done | browser | – | |
| C04 | Fake controls removed | done | browser | – | |
| X04 | Pending invitees see only the invitation | done | unit, browser | direct page links passed (SYNC-02) | |
| X05 | Email origin, HTTPS, cookies | done | unit | – | Real SMTP |
| M02 | Groq key in user-secrets | yours | – | – | Works in the test instance |
| C05 | AI safety and honest badges | done | unit, browser | – | |
| C06 | "Why these" panel | done for new and older results | unit, browser | – | A real AI adjustment has not been seen yet |
| X06 | Honest admin settings | partial | unit, browser | – | Zoom and digest are stored but do nothing |
| X07 | Admin layout and labels | done | browser | – | |
| C07 | Plan in a sentence | done | unit, browser with real AI | – | |
| X08 | Hide test data, demo seeder, cleanup SQL | done | unit | – | Cleanup not run on the dev database (D8) |
| X09 | URL escaping, copy fixes | done | unit, browser | – | |
| C08 | Midday visual review | done as browser sweeps | browser | – | No separate `review-midday.md` was written |
| X10 | Wish accuracy set | done (32 wishes) | unit; live run on the first 20 only | – | Live run on the new set |
| C09 | Compromise assistant | done | unit, browser | – | |
| X11 | Partner hub fixes | done | unit, browser | – | |
| X12 | Messages and notifications | done | browser | – | |
| C10 | Share message and calendar | done | unit, browser | – | |
| X13 | Codex reviews Claude's AI code | done | – | – | |
| X14 | Tests for the new rules | done | unit | – | |
| C11 | Claude reviews Codex's code | done through `14684a9` ([latest](review-claude-on-codex-batch17.md), [before](review-claude-on-codex-batch16.md)) | – | – | |
| C12 | Interface polish | done | browser | – | |
| X15 | AI health | done | unit, browser with real AI | – | |
| C13 | Browser regression | done six times ([latest](regression-6.md)) | browser | – | Your manual pass |
| X16 | Simplify the code | partial | unit, browser | – | Very large partner view, which still loads the sample file `providers-data.js` |
| C14 | Fix frontend bugs | done for bugs found so far (B30–B35 added) | browser | – | |
| X17 | Fix backend bugs | partial | unit | – | Open: R18-01 to R18-05; R17-01, 03 to 07, 09, 11 to 14; H5, H7; R2, R5, R7, R8. Fixed: R17-02, 08, 10, R3, H1, H3, H6 |
| C15 | Accepted simplifications | done for page helpers and unused files | browser | – | The partner view stays as in X16 |
| C16 | Fresh database install | done, repeated with 11 migrations | browser | – | Your own walk-through |
| X18 | README and guides | done except your parts | – | – | "Why I built it", "Credits" |
| C17 | Final review | **prepared, not done** | – | – | Needs Codex's fixes, the merge into `finish/day-v2` and your manual pass |
| X19 | Change log and reports | done through Batch 18 | – | – | |
| M03 | Rehearsal, backup, tag | yours | – | – | New demo copy and steps ready: [demo-update.md](demo-update.md) |

## Optional tasks

| Task | What | Code | Automated | Yasmeen | Still open |
|---|---|---|---|---|---|
| Q1 | Wish preview | done | unit, browser with real AI | – | |
| Q2 | Tie explainer | done | unit, browser | – | |
| Q3 | Memory recap | done | unit, browser | – | |
| Q4 | Fairness meter | done | unit, browser | – | |
| Q5 | Homepage | done; seven unused files deleted | browser | – | |
| Q6 | Old preference fields | done | unit | – | |
| Q7 | Recheck inside the save | done | unit (SQLite cannot test SQL Server locks) | – | |
| Q8 | Listing writer | done | unit | – | |
| Q9 | Report triage | done | unit | – | |
| Q10 | Describe-it search | off | unit | – | Stays off for this release |
| Q11 | Photos, avatars, mail quota | partial: photos and the approved email limits work | unit, browser | – | Moving older photos |
| Q12 | Vote chips, events workspace | done | browser | – | |
| Q13 | Profile around planning | done | browser | – | Budget and favourite areas are not shown |
| Q14 | Public deployment | not started | – | – | See below |

## Decisions only you can make

1. Two-person rooms: should the group budget limit be hidden, since each can work out the other's budget?
2. Should members be told when the top 3 is ready, not only when voting opens?
3. Is 12 sign-ups an hour per network enough for a class or demo? The number is approved, but the 13th person gets no account (R18-01).
4. What exactly should Zoom and the weekly digest do?

**Decided in Batch 18 and built:** the email limit numbers, reservations only at the locked date and time (R3), darker labels, demo room 3 replaced and room 4 kept.
**Decided earlier and merged:** organiser cities, who sees a member's photo, an email limit,
unavailable options, and the meaning of price 0. **Done:** the seven unused files are deleted.

## Not ready outside the code

| Area | State |
|---|---|
| Real email (SMTP) | Code and checks exist. No account is configured and no real message was ever sent |
| Zoom | A stored setting only. No meeting is created. Needs a decision on what it controls |
| Weekly digest | A stored setting only. Nothing is sent. Needs recipients, timing and content |
| Deployment | Not started. Needs a server, HTTPS certificate, SQL Server, secrets, tested SMTP and a backup plan: [configuration.md](configuration.md#deployment) |
