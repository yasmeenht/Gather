# Final review (C17): preparation

**This is not the final review.** Codex's work through `49fe089` is merged and tested here. The review still needs his newer commits, the merge
into `finish/day-v2`, and Yasmeen's manual pass.

## Readiness by area (22 Dec 2026, branch `claude/batch15`)

| Area | State | Missing before "ready" |
|---|---|---|
| Accounts and security | automated checks pass | real email; manual pass |
| Planning (create → final plan) | automated checks pass | defects R17-01 to R17-06; manual pass |
| Voting | automated checks pass, now with ties and revotes | manual pass |
| Partners and reservations | automated checks pass, now with a new listing and a restaurant table | manual pass |
| Events | automated checks pass | manual pass |
| Memories | automated checks pass | manual pass |
| Admin | automated checks pass | manual pass |
| AI | works with fallbacks | rate limit; a new accuracy run |
| Documentation | complete for this branch | "Why I built it" and "Credits" by Yasmeen |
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

1. ~~Codex's scoring merged into `claude/batch15` and tested.~~ Done. 2. ~~Join `49fe089`.~~ Done in Batch 17. 3. Codex fixes the open defects; merge his newer commits and test again.
3b. Merge into `finish/day-v2`, then update and rehearse the demo: [demo-update.md](demo-update.md). 4. Manual pass by Yasmeen: [manual-test-checklist.md](manual-test-checklist.md). 5. Complete this review.
