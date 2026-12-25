# Batch 15 checkpoint: new scoring integrated

22 Dec 2026 · branch `claude/batch15` · Codex through exactly `98ffffc`, no conflicts · recovery branch `backup/claude-batch15-before-scoring`.
Nothing pushed or deleted. `finish/day-v2`, the running demo, the original databases, Rooms 20–22 and the seven files waiting for approval are unchanged.

## What changed

| | Before | Now |
|---|---|---|
| Places compared | best eight | every eligible place |
| Points and match percentage | the AI, checked by C# | C# |
| Order | the AI | C#: score, then date, time, name |
| The AI's part | order, points, limits | may move the six maximums by up to 5, the same for every place |
| Sent to the AI | budgets, places, prices, wishes | six numbers and the wishes without names |

Details: [recommendation-scoring.md](../../recommendation-scoring.md). Test results: [regression-3.md](regression-3.md).

## Task statuses

| Task | Status |
|---|---|
| C06 Analysis panel and badges | implemented, automated checks pass |
| C08 Visual review | page sweep repeated at three widths, no defects |
| C11 Review of Codex's code | done through `98ffffc` |
| C13 Regression | run 3 complete |
| C14 Frontend bugs | B16–B18 fixed |
| X15 AI health | wording updated, automated checks pass |
| X10 AI accuracy | **not measured** for the current version |
| X17 Backend bugs | partial: H2 and H4 fixed; H1, H3, H5, H6, H7 open |
| X18, X19 Documentation | updated; "Why I built it" and "Credits" are yours |
| C15, X16 Simplification | partial, unchanged |
| Q5 Homepage | partial: waiting for approval to delete the seven files |
| C17 Final review | prepared, **not complete** |

Every other task is unchanged: [master-plan-status.md](../planning/master-plan-status.md). Automated results are not personal verification.

## Commits

| Commit | What |
|---|---|
| `e3a3ea6` | Merge of Codex `98ffffc` |
| `cec7949` | C06, C14 |
| `2e0cba8` | X15 |
| the commit that adds this file | documentation |

## Next

1. Codex: H1 (after your decision), H3, H6; consider H7.
2. Merge `claude/batch15` into `finish/day-v2`, rebuild the demo and rehearse.
3. Your manual pass, then the final review.
