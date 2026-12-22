# Final review (C17): preparation

**This is not the final review.** It can be done only after Codex's branch is merged and tested together with this one, and after Yasmeen's manual pass.

## Readiness by area (22 Dec 2026, branch `claude/batch15`)

| Area | State | Missing before "ready" |
|---|---|---|
| Accounts and security | automated checks pass | real email; manual pass |
| Planning (create → final plan) | automated checks pass, also with Codex's `49fe089` | that merge; manual pass |
| Voting | automated checks pass, now with ties and revotes | manual pass |
| Partners and reservations | automated checks pass, now with a new listing and a restaurant table | manual pass |
| Events | automated checks pass | merge of `49fe089` (organiser cities) |
| Memories | automated checks pass | manual pass |
| Admin | automated checks pass | manual pass |
| AI | works with fallbacks | rate limit; a new accuracy run |
| Documentation | complete for this branch | "Why I built it" and "Credits" by Yasmeen; update after the merge |
| Deployment | not started | see [configuration.md](configuration.md#deployment) |

## Five biggest demo risks

| # | Risk | Prepare |
|---|---|---|
| 1 | Groq answers 429 and AI features use their fallback | Say it is designed that way; show rooms 3 and 4, whose AI rankings are already saved |
| 2 | Merging or rebuilding just before the demo changes what it shows | Merge early, rebuild, restore the demo data, rehearse once; keep the old build |
| 3 | A room is used up during rehearsal | Run `restore-demo.ps1` before the real demo |
| 4 | Two roles in one browser sign each other out | Three windows, as in [demo-guide.md](demo-guide.md) |
| 5 | A question about the AI score | Answer from [recommendation-scoring.md](recommendation-scoring.md): C# gives every point; the AI may only adjust how much each part counts. Rooms 3, 4 and 7 were saved by the older method and say so |

## Order of the remaining work

1. ~~Codex's scoring merged into `claude/batch15` and tested.~~ Done. 2. Join `49fe089`: [integration-batch16.md](integration-batch16.md); decide R3. 3. Merge into `finish/day-v2`, rebuild the demo and rehearse.
4. Manual pass by Yasmeen. 5. Complete this review.
