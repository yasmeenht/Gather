# Gather documentation

Start here. The first table is current and maintained. The second is history: useful evidence, but not
a description of today's code.

## Current guides

| I want to… | Read |
|---|---|
| Set the project up and run it | [../README.md](../README.md), then [fresh-install.md](fresh-install.md) to prove it on an empty database |
| Understand how the parts fit together | [architecture.md](architecture.md) |
| Follow the backend step by step (junior-friendly) | [backend-explained.md](backend-explained.md) |
| Understand the tables | [database.md](database.md), interactive viewer in [claudeDatabase/database.html](claudeDatabase/database.html) |
| See what a user can do from start to finish | [business-cycles.md](business-cycles.md) |
| Know what the AI does, and does not do | [ai-features.md](ai-features.md), measured results in [ai-benchmark.md](ai-benchmark.md) |
| Calculate a match score by hand | [recommendation-scoring.md](recommendation-scoring.md), interactive version in [scoring-flow.html](scoring-flow.html) |
| Know who may do what | [security.md](security.md) |
| Configure email, AI, or a server | [configuration.md](configuration.md) |
| Run or write tests | [testing.md](testing.md), manual list in [manual-test-checklist.md](manual-test-checklist.md) |
| Give the demo | [demo-guide.md](demo-guide.md); update and rehearse it: [demo-update.md](demo-update.md) |
| See where every planned task stands | [master-plan-status.md](master-plan-status.md) |
| See what is unfinished | [limitations.md](limitations.md) |
| See the proposed backend folders | [backend-organization-proposal.md](backend-organization-proposal.md) (not applied) |
| See what changed | [CHANGELOG-day-v2.md](CHANGELOG-day-v2.md) |

## Latest reviews

| Document | Task |
|---|---|
| [batch17-report.md](batch17-report.md) | The current checkpoint |
| [review-claude-on-codex-batch16.md](review-claude-on-codex-batch16.md) | C11: open defects for Codex |
| [regression-5.md](regression-5.md) | C13: latest browser regression |
| [batch16-report.md](history/batch16-report.md), [regression-4.md](history/regression-4.md) | Frontend completion |
| [batch15-scoring-report.md](history/batch15-scoring-report.md), [regression-3.md](history/regression-3.md) | The new scoring, ranking checks and open backend items |
| [batch15-report.md](history/batch15-report.md), [regression-2.md](history/regression-2.md) | Batch 15 before the new scoring |
| [regression-1.md](history/regression-1.md) | C13: first regression, and the unused files (since deleted) |
| [review-claude-on-codex.md](history/review-claude-on-codex.md) | C11: earlier review of Codex's backend work |
| [final-review.md](final-review.md) | C17: preparation only |

## History (kept as evidence, not maintained)

| Document | What it was |
|---|---|
| `batch10-report.md` … `batch14-report.md`, `batch10-security-review.md` | Reports of earlier batches |
| `Gather-Security-Audit.md` | The security audit whose G-numbers are used across the project |
| `X05-security-handoff.md`, `X06-backend-handoff.md`, `api-contract-sync08.md` | Handoffs that have since been integrated |
| `integration-batch16.md` | Steps of the Batch 16 merge, done in Batch 17 |
| `regression-checklist.md` | Replaced by `manual-test-checklist.md` |
| `codebase-review-plan.md` | The plan written before the cleanup batches |
| `sample-data-remaining.md` | Sample-data audit of 6 Dec. Superseded: see its first lines |
| `demo-scenario.md` | The earlier four-room demo. Superseded by `demo-guide.md` |
| `Gather-plan-Dec11-22.md`, `gather-roadmap.html`, `Gather-Master-Plan.html`, `day1-guide.html`, `day2-guide.html` | Planning and study material |
| `Gather-Master-Plan-V2.html` | The live task tracker (its progress is stored in the browser) |
| `ui-audit-2026-12-12/`, `request-statuses.jpg` | Audit evidence and a status sketch |
| `cleanup-audit-data.sql`, `validate-claudeDatabase.js` | Helper scripts: a data audit query and a check of the database viewer |
