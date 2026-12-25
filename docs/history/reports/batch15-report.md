# Batch 15 report

> The new scoring was integrated afterwards: [batch15-scoring-report.md](batch15-scoring-report.md).

22 Dec 2026 · branch `claude/batch15`, from `claude/batch14` · nothing pushed or deleted, `finish/day-v2` and the running demo unchanged.

## Tasks

| Task | Result |
|---|---|
| Integration | Codex through exactly `617bdc5`, no conflicts. Codex's later commit `98ffffc` is **not** included |
| X15 | AI health now separates live answers since the last start, main and backup model, failed tries, and saved rankings. It says that accuracy is measured elsewhere |
| C06 | "Why these" matches the code: in AI rankings the AI gives the points, C# checks them and writes the reasons |
| C13 | All 15 cycles run, including every earlier gap: [regression-2.md](regression-2.md) |
| C14 | Four frontend bugs fixed (B12–B15). The important one: locking a plan could fail because the form always offered 20:00 |
| C08 | Every page swept at 375, 768 and 1440 px. No separate midday document |
| C15 | No new cleanup beyond unreachable event wording. Still partial |
| X18, X19 | Index, architecture, AI, testing, environments, limitations and change log updated |
| Q5 | Partial. The seven unused files are kept until you approve deleting them |
| C17 | Prepared only. Not complete |
| Tracker | Every task reconciled in [master-plan-status.md](../planning/master-plan-status.md). The tracker file and its saved progress were not touched |

## Checks

| Check | Result |
|---|---|
| Build | 0 warnings, 0 errors |
| Unit tests (without `LocalDb`) | 435 passed, 3 skipped (they call the real AI), 0 failed |
| Browser cycles | 372 passed, 4 failed: 2 are H1 (backend wording), 2 were B12 and passed after the fix |
| Page sweep, 3 widths | no script errors, sideways scrolling or broken images |
| Real AI | sentence and wish answered; the share message met the provider's limit and used its template |

These are automated results, not personal verification. No accuracy benchmark was run.

## Commits

| Commit | What |
|---|---|
| `036b93a` | Merge of Codex through `617bdc5` |
| `99ae34c` | X15 |
| `c52bdf1` | C06 |
| `cbe12da` | C14, lock form |
| `0ecac24` | C14, partner setup |
| the commit that adds this file | documentation |

## Remaining defects

Backend, for Codex: H1 to H5 in [regression-2.md](regression-2.md#backend-handoff-for-codex) and R2 to R8 in
[review-claude-on-codex.md](../reviews/review-claude-on-codex.md). Frontend: repeated page helpers and the very large partner view (C15, X16).

## The running demo

The demo still runs the older build, so B12 is present there. Locking **Room 3** offers 20:00 and is refused: choose 12:00 instead.
The guide's Room 4 step is not affected, because an activity session sets its own time.

## Before the next merge

1. Codex finishes Batch 15 scoring and names the last commit to merge.
2. Confirm whether the saved points in an AI ranking still come from the AI. If not, update together: the "Why these" text and "AI" column
   (`recommendations.js`), [recommendation-scoring.md](../../recommendation-scoring.md) step 4, [ai-features.md](../../ai-features.md) and the tie explainer.
3. Confirm that rooms with an already saved top 3 still open unchanged.
4. Run the unit tests and the 15 cycles again on a new database, then merge into `finish/day-v2`.
5. Rebuild and rehearse the demo.
