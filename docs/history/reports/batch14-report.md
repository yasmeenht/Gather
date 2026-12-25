# Batch 14 report: frontend, organization, documentation

22 Dec 2026 · branch `claude/batch14`, from `e0fb4ce` · safety branch `backup/finish-day-v2-before-batch14` · nothing pushed, Codex's work not merged.
All results are **automated**. Nothing here is Yasmeen's personal verification.

## 1. Master Plan tasks

| Task | State | Detail |
|---|---|---|
| C13 Browser regression | done | [regression-1.md](regression-1.md); gaps are listed there |
| C14 Fix regression bugs | done for the frontend | 11 fixed; two backend items handed over |
| C11 Review of Codex | done for committed service code | [review-claude-on-codex.md](../reviews/review-claude-on-codex.md); uncommitted work not read |
| X18 Documentation | done except Yasmeen's own sections | README "Why I built it this way" and "Credits" |
| C15 Simplification | **partial** | helper copies in ten page scripts, the 3,000-line partner page and unused `prototype.css` rules remain |
| Q5 Homepage | **partial** | old files wait for approval (D2) |
| C17 Final review | **preparation only** | [final-review.md](final-review.md) |
| C08 Visual review | **partial** | covered by the 141-page crawl; no separate `review-midday.md` |
| X19 Changelog | **partial** | Batch 14 added; "What I learned" is Yasmeen's |
| Q12, Q13 | **partial** | unchanged: events workspace consistency; empty right side of the profile at 1440 |

## 2. Folder organization

- The structure is sound: thin controllers, one service folder per area, one folder per page.
- No unreferenced views and no broken links to files. Temporary output, photos, mail and test accounts are git-ignored.
- **Improved:** ten pages each carried a copy of about 6,000 lines of the same CSS, plus fonts and icons. These now exist once.
- **Unused:** seven files, kept until approved ([list](regression-1.md#files-waiting-for-approval)).
- **Backend:** proposal only, [backend-organization-proposal.md](../planning/backend-organization-proposal.md).

## 3. Documentation

- **New:** index, architecture, database, business cycles, scoring with a worked example, security, configuration and deployment, testing, limitations.
- **Corrected:** several documents, including the demo guide, said the AI writes the Top 3 reasons and only re-orders. In fact C# writes the reasons, and the AI
  gives the points behind the match percentage.
- **Marked as history, nothing deleted:** earlier reports, handoffs, the old demo scenario, the sample-data audit.
- **Gaps:** Yasmeen's own sections; AI documents need an update after Codex's branch is merged; deployment is a checklist that nobody has tried.

## 4. Test results

| Check | Result |
|---|---|
| Unit tests (without `LocalDb`) | 419 passed, 2 skipped, 0 failed |
| Page crawl | 141 page views at 375, 768 and 1440: no script errors, sideways scrolling or broken images |
| Business cycles | all 15 exercised; every check passes except the price-0 wording (backend) |
| AI on, spot check | plan sentence and wish labels answered by the AI; the album recap used its template |
| Build, JavaScript parse | no warnings or errors |

## 5. Backend handoff

- **H1** price 0 shown as "From 0 JD per person". **H2** leftover text "This opens on Day 7". Steps: [regression-1.md](regression-1.md#for-the-backend-codex).
- **R1–R4** (should fix) and R5–R8 (nice to have): [review-claude-on-codex.md](../reviews/review-claude-on-codex.md). R1, who decides the match percentage, matters most.

## 6. Commits

| Commit | Content |
|---|---|
| b0481b8 | unreachable code removed |
| eacaabf | shared fonts, styles and icons |
| 75962c1 | page and accessibility fixes, hidden hub screens removed |
| fc05762 | regression fixes |
| 3a3b128 | percent sign |
| next | documentation |

52 application files changed: about 6,500 lines added and 48,000 removed (mostly the CSS copies). The full list: `git diff --stat e0fb4ce claude/batch14`.

## 7. Left untouched

The demo on port 5299 and its database, the development database, Rooms 20–22, the tracker, local configuration, screenshots and backups.
**Merging this branch into `finish/day-v2` changes the files the demo serves**, so rebuild and rehearse after merging.
The test database `GatherBatch14Test` is kept so the regression can be repeated after the merge.

## 8. Remaining

1. Merge with Codex's branch, then repeat all tests.
2. Decisions: [limitations.md](../../limitations.md), plus R1 and R3.
3. Zoom, weekly digest, real SMTP, older photo migration, public deployment: tracked, not started.
4. Yasmeen's manual pass.
