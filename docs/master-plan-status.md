# Master Plan V2: where every task stands

23 Dec 2026, final delivery, branch `finish/day-v2` (includes Codex through `0a07420`). **This page is the maintained tracker.** It does not change `Gather-Master-Plan-V2.html` or the progress saved in your browser.

**How to read it**

- **Code**: done, partial, not started, or off (built but switched off).
- **Automated**: *unit* = xUnit tests, *browser* = Playwright script on a separate database. "–" = none.
- **Yasmeen**: only results written into the tracker file. Progress ticked in your own browser is stored there and
  cannot be read from here, so a "–" may be out of date. Automated results never count as personal verification.

## Summary: the 49 tasks

The 49 are C01–C17, X01–X19 and Q1–Q13. AU1–AU3 (finished audits), M01–M03 (yours) and Q14 (deployment) are listed below but not counted.

| | Count | Share | Tasks |
|---|---|---|---|
| **Implementation** done | 47 of 49 | 96% | |
| prepared only | 1 | 2% | C17 |
| built, off by decision | 1 | 2% | Q10 |
| **Automated checks** exist and pass | 43 of 49 | 88% | With emails written to files, a pretend call server |
| not applicable (Git, reviews, documents) | 6 | 12% | C01, C11, C17, X13, X18, X19 |
| **Live integration** checked | 1 of 5 | | Works live: Groq (the demo's room 3; accuracy measured: [ai-benchmark.md](ai-benchmark.md)). Older photos (Q11) are copied; seen on a copy of the real data. **Not yet:** real email (X05), Jitsi call and digest by real email (X06) |
| **Yasmeen** verified completely | 1 of 49 | 2% | X02 |
| tested in part | 4 | 8% | C02, C03, C04, X04 |
| not recorded | 44 | 90% | Use [manual-test-checklist.md](manual-test-checklist.md) |

Implementation and automated results are tracked independently from live activation and personal verification.

**Required and blocked from outside:** real SMTP delivery (X05), a protected Jitsi deployment and live weekly digest delivery (X06). What each needs is at the end of this page.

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
| C06 | "Why these" panel | done for new and older results | unit, browser | – | |
| X06 | Honest admin settings, Jitsi Meet and weekly digest | done, both switched off | unit, browser | – | A protected Jitsi host and real email |
| X07 | Admin layout and labels | done | browser | – | |
| C07 | Plan in a sentence | done | unit, browser with real AI | – | |
| X08 | Hide test data, demo seeder, cleanup SQL | done | unit | – | Cleanup not run on the dev database (D8) |
| X09 | URL escaping, copy fixes | done | unit, browser | – | |
| C08 | Midday visual review | done as browser sweeps | browser | – | No separate `review-midday.md` was written |
| X10 | Wish accuracy set | done (44 wishes and 12 held out) | unit, **live run on 23 Dec**: held out 92% precision, 88.5% recall | – | |
| C09 | Compromise assistant | done | unit, browser | – | |
| X11 | Partner hub fixes | done | unit, browser | – | |
| X12 | Messages and notifications | done | browser | – | |
| C10 | Share message and calendar | done | unit, browser | – | |
| X13 | Codex reviews Claude's AI code | done | – | – | |
| X14 | Tests for the new rules | done | unit | – | |
| C11 | Claude reviews Codex's code | done through `fbc1956` ([final handoff](handoff-codex-final.md)) | – | – | |
| C12 | Interface polish | done | browser | – | |
| X15 | AI health | done | unit, browser with real AI | – | |
| C13 | Browser regression | done nine times ([latest](regression-9.md)) | browser | – | Your manual pass |
| X16 | Simplify the code | done | unit, browser | – | The partner page is split into 22 files; prototype and sample data are gone |
| C14 | Fix frontend bugs | done for bugs found so far (B42–B47 added) | browser | – | |
| X17 | Fix backend bugs | done | unit, browser | – | No S1–S3 open. Two S4: H5, H7 ([list](handoff-codex-final.md)) |
| C15 | Accepted simplifications | done for page helpers and unused files | browser | – | |
| C16 | Fresh database install | done, repeated on the final code | browser | – | Your own walk-through |
| X18 | README and guides | done except your parts | – | – | "Why I built it", "Credits" |
| C17 | Final review | **prepared, not done** | – | – | Technical part done. Needs your manual pass: [final-review.md](final-review.md) |
| X19 | Change log and reports | done: [final-report.md](final-report.md) | – | – | |
| M03 | Rehearsal, backup, tag | yours | – | – | Demo, scripts and steps ready: [demo-update.md](demo-update.md) |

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
| Q11 | Photos, avatars, mail quotas | done | unit, browser | – | The 5 older photos were copied to private storage on 23 Dec; the originals are kept. Look at one in a partner's profile |
| Q12 | Vote chips, events workspace | done | browser | – | |
| Q13 | Profile around planning | done | browser | – | Budget and favourite areas are not shown |
| Q14 | Public deployment | not started | – | – | See below |

## Decisions only you can make

1. Which protected Jitsi host and approved SMTP sender will Gather use?

**Settled by the final version:** nobody sees budget amounts or scores; members are told when the top 3 is ready; the limit of 12 sign-ups an hour stays, says so clearly,
and only the demo raises it. The group's choices, diets and free hours are private too (Codex `fbc1956`).
**Decided in Batch 18 and built:** the email limit numbers, reservations only at the locked date and time (R3), darker labels, demo room 3 replaced and room 4 kept.
**Decided earlier and merged:** organiser cities, who sees a member's photo, an email limit,
unavailable options, and the meaning of price 0. **Done:** the seven unused files are deleted.

## Not ready outside the code

| Area | State |
|---|---|
| Real email (SMTP) | Code and checks exist. No account is configured and no real message was ever sent |
| Jitsi Meet | Integrated and disabled until a protected HTTPS host and admission checks are approved |
| Weekly digest | Implemented. Opt-in, scheduler and duplicate prevention passed with simulated mail. Live delivery awaits credentials and approval |
| Deployment | Not started. Needs a server, HTTPS certificate, SQL Server, secrets, tested SMTP and a backup plan: [configuration.md](configuration.md#deployment) |
