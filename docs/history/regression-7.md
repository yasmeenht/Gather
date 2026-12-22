# Browser regression 7 (C13): final code

23 Dec 2026. **Automated** runs by Claude in Microsoft Edge, not Yasmeen's own verification. Code: `claude/batch15` with Codex's `20c50ab`.
Databases: `GatherBatch18Test` (port 5322), `GatherFinalFresh` (5324, empty start), `GatherFinalDemo` (5300, the published demo).

| Part | Passed | Failed at the end |
|---|---|---|
| Unit tests (without `LocalDb`) | 450, 3 skipped | 0 |
| The 15 business cycles | 378 | 0 |
| Rules: lost options, limits, old pages, prices, regions, free entry, locked reservations, sign-up | 214 | 0 |
| Every tab of the four partner types, with real saving | 114 | 0 |
| Partner application, subscription, public partner pages | 31 | 0 |
| No score, budget or distance on the planning pages (7 rooms) | 42 | 0 |
| All admin pages | 70 | 0 |
| Fresh installation | 61 | 0 |
| Final demo, from start to finish, after a real restore | 37 | 0 |

- **Every page at 375, 768 and 1440 px (47 pages):** no script error, sideways scrolling or broken picture. A few links are lower than 24 px on a phone.
- **Every page with its API failing (47):** no script error. One endless "Loading…" on the dashboard was found and fixed.
- **Contrast (94 views):** no real failure. White text on photos and the decorative "gather" in the footer are still reported; both are false alarms.
- **Script code in every stored text:** never ran on any page.
- **Real AI:** the final demo's room 3 was ranked with a live answer that changed four of the six weights (each by 5, the allowed limit), and English wishes were read. The free Groq limit was reached often (HTTP 429), and the
  fallbacks worked each time. Accuracy was not measured again.

**Failures on the way.** Most were old expectations in the scripts: changed wording, a room in another state, a test account that could not sign in.
They were corrected and run again. The real faults are below.

## Fixed in this batch

| # | Sev. | Was |
|---|---|---|
| B37 | S2 | The import of demo places failed on a fresh installation: its data file had just been removed as unused in this batch |
| B38 | S2 | The admin's "Review" window for a partner application did not open |
| B39 | S3 | The manager's fairness panel showed percentages that include private budgets |
| B40 | S3 | Dashboard: "Recently completed" kept saying "Loading…" when the rooms could not be loaded |
| B41 | S3 | Some partner and admin pages still contained sample data, or buttons that only seemed to work |

## Not tested

A real mailbox, a phone, another browser, a screen reader, the setup inside Visual Studio, and many people at the same moment.
