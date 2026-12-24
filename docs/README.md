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
| Find an address or an action | [addresses.md](addresses.md) |
| See how the pages became traditional MVC, and what differs | [mvc-conversion.md](mvc-conversion.md) |
| Know what the AI does, and does not do | [ai-features.md](ai-features.md), measured results in [ai-benchmark.md](ai-benchmark.md) |
| Understand how the top 3 is chosen | [recommendation-scoring.md](recommendation-scoring.md), interactive version in [scoring-flow.html](scoring-flow.html) |
| Know who may do what | [security.md](security.md) |
| Configure email, AI, or a server | [configuration.md](configuration.md) |
| Run or write tests | [testing.md](testing.md), manual list in [manual-test-checklist.md](manual-test-checklist.md) |
| Give the demo | [demo-guide.md](demo-guide.md); set up, reset and switch over: [demo-update.md](demo-update.md) |
| See where every planned task stands | [master-plan-status.md](master-plan-status.md) |
| See what is unfinished | [limitations.md](limitations.md) |
| See the proposed backend folders | [backend-organization-proposal.md](backend-organization-proposal.md) (two of ten applied) |
| See what changed | [CHANGELOG-day-v2.md](CHANGELOG-day-v2.md) |

## Latest reviews

| Document | Task |
|---|---|
| [final-report.md](final-report.md) | **The current checkpoint** |
| [handoff-codex-final.md](handoff-codex-final.md) | C11: open backend findings |
| [regression-9.md](regression-9.md) | C13: latest browser regression |
| [final-review.md](final-review.md) | C17: preparation only |

## History (kept as evidence, not maintained)

Everything in [`history/`](history) describes the project at an earlier date.

| In `history/` | What it was |
|---|---|
| `batch10-report.md` to `batch18-report.md`, `batch15-scoring-report.md`, `regression-1.md` to `regression-8.md` | Reports and browser runs of earlier batches |
| `review-claude-on-codex.md`, `review-claude-on-codex-batch16.md` and `-batch17.md`, `batch10-security-review.md` | Earlier reviews. Items H5, H7 and R2 to R8 are explained there and in `regression-3.md` |
| `X05-security-handoff.md`, `X06-backend-handoff.md`, `api-contract-sync08.md`, `integration-batch16.md` | Handoffs that have since been integrated |
| `demo-scenario.md`, `regression-checklist.md`, `sample-data-remaining.md`, `codebase-review-plan.md` | Replaced by the current guides |
| `Gather-plan-Dec11-22.md`, `gather-roadmap.html`, `Gather-Master-Plan.html`, `day1-guide.html`, `day2-guide.html`, `request-statuses.jpg` | Planning and study material |

Still in this folder because they are in use: `Gather-Security-Audit.md` (the G-numbers), `Gather-Master-Plan-V2.html` (your own tracker; its progress
lives in your browser), `ui-audit-2026-12-12/`, `screenshots/` (pages before the redesign), `cleanup-audit-data.sql` and
`validate-claudeDatabase.js` (helper scripts).
