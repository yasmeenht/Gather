# Batch 17: integration, review and preparation

22 Dec 2026 · `claude/batch15` from `d8d830b` · recovery branch `backup/claude-batch15-before-batch17`.
Nothing pushed. The running demo, `finish/day-v2`, the development database and Rooms 20–22 are unchanged.

| Commit | What |
|---|---|
| `23d3514` | Merge of Codex's Batch 16, exactly `49fe089`. No conflicts |
| `3238d70` | Page fixes B24–B29 |
| the commit with this report | Documents |

| Asked for | Result |
|---|---|
| 1. Integration and full rerun | Passed: [regression-5.md](regression-5.md) |
| 2. Review of Codex's work | 14 findings, five of them S2: [review-claude-on-codex-batch16.md](../reviews/review-claude-on-codex-batch16.md) |
| 3. New rules in the pages | Work on all pages. Preferred area and trip region reach the page correctly but do not score correctly (R17-04, R17-05) |
| 4. Pages, accessibility, errors | Six fixes. Label colours wait for a decision |
| 5. Documents | Scoring, AI, cycles, database and its viewer, security, configuration and testing corrected. The viewer's 56 tables and 517 columns match the real database exactly |
| 6. Fresh install | Passed on `GatherBatch17Fresh`: [fresh-install.md](../../fresh-install.md) |
| 7. Manual checklist | [manual-test-checklist.md](manual-test-checklist.md) |
| 8. 49 tasks | [master-plan-status.md](../planning/master-plan-status.md) |
| 9. Demo update | [demo-update.md](demo-setup.md), tried on a copy |
| 10. SMTP, Zoom, weekly digest | Still required, still open |

## Blockers

| For | What |
|---|---|
| Codex | R17-01 to R17-05 before the merge into `finish/day-v2`; then his newer work needs its own review and regression |
| Yasmeen | Email limit numbers, SMTP account, Zoom and digest guides, manual pass, the decisions in the status page |

Databases left on the SQL Server service for checking: `GatherBatch17Test` (contains injected test text), `GatherBatch17Fresh`, `GatherBatch17Rehearsal`.
