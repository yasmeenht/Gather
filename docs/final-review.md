# Final review (C17): preparation

**This is not the final review.** All code is merged and tested on `claude/batch15`. The review still needs the merge into `finish/day-v2` and Yasmeen's manual pass.

## Readiness by area (23 Dec 2026, branch `claude/batch15`)

| Area | State | Missing before "ready" |
|---|---|---|
| Accounts and security | automated checks pass | real email; manual pass |
| Planning (create → final plan) | automated checks pass | manual pass |
| Voting | automated checks pass | manual pass |
| Partners and reservations | automated checks pass | manual pass |
| Events | automated checks pass | manual pass |
| Memories | automated checks pass | manual pass |
| Admin | automated checks pass | manual pass |
| AI | works with fallbacks | free limit of Groq; accuracy measured on 23 Dec |
| Documentation | complete for this branch | "Why I built it" and "Credits" by Yasmeen |
| Deployment | not started | see [configuration.md](configuration.md#deployment) |

## Five biggest demo risks

| # | Risk | Prepare |
|---|---|---|
| 1 | Groq answers 429 and AI features use their fallback | Say it is designed that way; show room 3, whose AI answer is already saved |
| 2 | Merging or rebuilding just before the demo changes what it shows | The final demo is a separate copy. Merge early, publish, restore, rehearse; keep the old one |
| 3 | A room is used up during rehearsal | Run `tools/demo/restore-demo.ps1` before the real demo |
| 4 | Two roles in one browser sign each other out | Three windows, as in [demo-guide.md](demo-guide.md) |
| 5 | A question about the AI score | Answer from [recommendation-scoring.md](recommendation-scoring.md): C# gives every point; the AI may only adjust how much each part counts. Rooms 4 and 7 were saved by the older method and say so |

## Order of the remaining work

1. Merge into `finish/day-v2` and publish the demo: [demo-update.md](demo-update.md).
2. Manual pass by Yasmeen: [manual-test-checklist.md](manual-test-checklist.md).
3. "Why I built it this way" and "Credits" in the README, in Yasmeen's own words.
4. One rehearsal, then complete this review and tag the version.
