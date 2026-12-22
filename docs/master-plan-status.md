# Master Plan V2: where every task stands

22 Dec 2026, branch `claude/batch15` (includes Codex through `617bdc5`). This page does not change the tracker
(`Gather-Master-Plan-V2.html`) or its saved progress.

**How to read it**

- **Code**: done, partial, not started, or off (built but switched off).
- **Automated**: *unit* = xUnit tests, *browser* = Playwright script on a separate database. "–" = none.
- **Yasmeen**: only results written into the tracker file. Progress ticked in your own browser is stored there and
  cannot be read from here, so a "–" may be out of date. Automated results never count as personal verification.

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
| C06 | "Why these" panel | done | unit, browser | – | Wording must change with the next Codex merge |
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
| C10 | Share message and calendar | done | unit, browser | – | Free places say "0 JD" (H1) |
| X13 | Codex reviews Claude's AI code | done | – | – | |
| X14 | Tests for the new rules | done | unit | – | |
| C11 | Claude reviews Codex's code | done through `617bdc5` | – | – | Repeat for Codex's Batch 15 |
| C12 | Interface polish | done | browser | – | |
| X15 | AI health | done | unit, browser with real AI | – | |
| C13 | Browser regression | done twice | browser | – | Your manual pass |
| X16 | Simplify the code | partial | unit, browser | – | Repeated page helpers, very large partner view |
| C14 | Fix frontend bugs | done for bugs found so far | browser | – | |
| X17 | Fix backend bugs | partial | unit | – | H1–H3 |
| C15 | Accepted simplifications | partial | browser | – | As X16 |
| C16 | Fresh database install | done | browser | – | |
| X18 | README and guides | done except your parts | – | – | "Why I built it", "Credits"; scoring guide after the next merge |
| C17 | Final review | **prepared, not done** | – | – | Needs the final merge and your manual pass |
| X19 | Change log and reports | done through Batch 15 | – | – | |
| M03 | Rehearsal, backup, tag | yours | – | – | |

## Optional tasks

| Task | What | Code | Automated | Yasmeen | Still open |
|---|---|---|---|---|---|
| Q1 | Wish preview | done | unit, browser with real AI | – | |
| Q2 | Tie explainer | done | unit, browser | – | |
| Q3 | Memory recap | done | unit, browser | – | |
| Q4 | Fairness meter | done | unit, browser | – | |
| Q5 | Homepage | partial | browser | – | Seven unused files wait for approval (D2) |
| Q6 | Old preference fields | done | unit | – | |
| Q7 | Recheck inside the save | done | unit (SQLite cannot test SQL Server locks) | – | |
| Q8 | Listing writer | done | unit | – | |
| Q9 | Report triage | done | unit | – | |
| Q10 | Describe-it search | off | unit | – | Stays off for this release |
| Q11 | Photos, avatars, mail quota | partial | unit | – | G-10 and G-11 need decisions |
| Q12 | Vote chips, events workspace | done | browser | – | |
| Q13 | Profile around planning | done | browser | – | Budget and favourite areas are not shown |
| Q14 | Public deployment | not started | – | – | See below |

## Decisions only you can make

1. Two-person rooms: should the group budget limit be hidden, since each can work out the other's budget?
2. Should an event brief go only to organisers in the room's city?
3. Who may see a member's picture (G-10)?
4. How many emails may one person trigger (G-11)?
5. What happens if a saved option becomes unavailable before locking?
6. What does a price of 0 mean: free, or unknown (H1)?
7. May a restaurant or guide be asked for a time different from the locked plan (R3)?
8. May the seven unused files be deleted (D2)?
9. Should members be told when the top 3 is ready, not only when voting opens?

## Not ready outside the code

| Area | State |
|---|---|
| Real email (SMTP) | Code and checks exist. No account is configured and no real message was ever sent |
| Zoom | A stored setting only. No meeting is created. Needs a decision on what it controls |
| Weekly digest | A stored setting only. Nothing is sent. Needs recipients, timing and content |
| Deployment | Not started. Needs a server, HTTPS certificate, SQL Server, secrets, tested SMTP and a backup plan: [configuration.md](configuration.md#deployment) |
