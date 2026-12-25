# Browser regression 8 (C13): final integrated code

23 Dec 2026. **Automated** runs by Claude in Microsoft Edge, not Yasmeen's own verification. Code: `claude/batch15` with Codex's `fbc1956`.
Databases: `GatherBatch18Test` (port 5322), `GatherFinalFresh2` (5324, empty start), `GatherFinalDemo` (5300, the published demo).

| Part | Passed | Failed at the end |
|---|---|---|
| Unit tests (without `LocalDb`) | 461, 3 skipped | 0 |
| The 15 business cycles | 395 | 0 |
| Rules: lost options, old pages, prices, regions, free entry, limits, restarts, withdraw, decline, sign-up, partner settings | 202 | 0 |
| Every tab of the four partner types, with real saving | 126 | 0 |
| Partner application, subscription, public partner pages | 56 | 0 |
| No score, budget or other member's answers on the planning pages | 57 | 0 |
| All admin pages, with partner control and AI health | 127 | 0 |
| Fresh installation | 61 | 0 |
| Final demo, from start to finish, after a real restore | 37 | 0 |
| **Browser checks together** | **1061** | **0** |

- **Every page at 375, 768 and 1440 px (47 pages, 141 views):** no script error or broken picture. It found a dead link (B45) and one page that could become too wide (B46). On a phone, a few links are lower than 24 px.
- **Every page with its API failing:** no script error and no endless "Loading…".
- **Contrast (94 views):** no real failure. White or yellow text on photos and the decorative "gather" in the footer are reported; both are false alarms.
- **Script code in every stored text:** shown as text 987 times, never ran.
- **Real AI: not verified.** In the demo, 2 of 9 requests got a usable answer: 12 of the 14 failed tries were refused by the free Groq limit (HTTP 429), 2 did not pass Gather's checks. The fallbacks
  worked each time. Three wishes sent on their own got no answer. Room 3 of the demo keeps its earlier, real AI ranking. Accuracy was not measured on the final code.

## Found and fixed on the way

| # | Sev. | Was | Fixed by |
|---|---|---|---|
| R20-01 | S2 | Somebody who signed up first with another person's address kept a working password after the owner confirmed the account | Codex `30c0f0c`; password field on the code page |
| B42 | S3 | A declined request without a message said "Waiting for provider confirmation" | page |
| B43 | S3 | A restaurant or guide saw "Hidden by Gather" without the reason | page |
| B44 | S3 | The group summary would have shown a member's own choices as the group's, and "No time works for everyone", after the server stopped sending those details | page |
| B45 | S4 | The Gather logo on the partner's application and setup screens led nowhere | page |
| B46 | S4 | One very long word in a place's name pushed the voting cards off the screen | page |

Still open: [handoff-codex-final.md](../reviews/handoff-codex-final.md). No S1 or S2.

**Failures on the way.** The others came from the scripts: an old heading, two scripts using the same room, a renamed room, a date after the imported sessions, and Gather's own limit of invitations
per address, which stopped a script as it should. They were corrected and run again.

## Not tested

A real mailbox, a phone, another browser, a screen reader, the setup inside Visual Studio, and many people at the same moment.
