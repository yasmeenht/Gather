# Gather's AI features in one page

**Rule of the whole app: AI proposes, C# decides.** C# finds the facts, filters, scores and saves. The
AI only sorts text into labels or words things, and every answer is checked before anyone sees it.

How the numbers work: [recommendation-scoring.md](recommendation-scoring.md).

## Real AI features (they call Groq)

| Feature | Where on the site | What it does | Service | Sent to the AI | Fallback if the AI fails |
|---|---|---|---|---|---|
| **Wish reading** | Preferences page, step 5 | Turns a member's own words into attributes they want or avoid. The member confirms or corrects them before submitting | `WishReader`, saved by `WishService` | Only the wish text, without emails and phone numbers, wrapped as untrusted input | The member picks the attributes by hand |
| **Plan in a sentence** | Create page, step 1 | Reads "dinner in Amman next Friday" into type, city and dates for the wizard | `PlanSentenceReader` | The sentence plus today's date and weekday | The wizard stays empty; you fill it in by hand |
| **Compromise assistant** | "Combine" page while answers come in, and on the Top 3 page, manager only | Words the general problems C# found ("no shared time", "fewer than three options") | `CompromiseWriter` (facts from `ConflictFinder`) | Problem ids and types. No names, budgets, diets or counts of people | C# template sentences |
| **Final-plan brief** | Final plan page, "Share the plan" | Friendly wording for the share message | `PlanBriefService` | Only *which* facts exist. The facts themselves and all names stay on the server | Template text. Date, place, map link, total and calendar file always come from C#. Dietary needs are not in the text |
| **Memory recap** | Gallery (shared album) of a completed Gather | A two-to-three-sentence memory of the outing | `MemoryRecapWriter` | Only whether captions and photos exist and how many people came. C# fills in names, place and date | Template recap |
| **Listing draft** | Partner hub, listing wizard | Drafts a tagline, description and tags | `ListingDraftWriter` | The partner's own public listing fields, notes with contact details removed, and the allowed tags | Empty draft; the partner writes it |
| **Report triage** | Admin → Reports → open report | Suggests a severity for the admin (only a suggestion) | `ReportTriage` | The kind of item and the reporter's reason, without contact details. No names or ids | No suggestion is shown; the admin decides |
| *Describe-it search* | *switched off for this release* | — | `DescribeSearch` | — | — |

## Deterministic C# (no AI, always the same answer)

- **Candidate search** (`CandidateService`, SQL): city, strict budget with required fees, opening hours or real sessions on days everyone is free, and straight-line distance when a member shares a starting point (`Geography`).
- **Scores and order** (`GroupScorer`, `OptionRanking`): one value per member, 70% average and 30% the least satisfied member: [recommendation-scoring.md](recommendation-scoring.md).
- **Fairness note** (`FairnessService`): one neutral sentence for the manager before the vote. It depends only on how many options were saved, so it says nothing about anybody. The measurement behind it stays in the database.
- **Conflict finding** (`ConflictFinder`): is there a shared time, and are there enough options. It never says whose answer, or which kind of answer, is in the way.
- **Vote counting and ties** (`VoteTally`); anonymous ballots (`VotingService`).
- **Final plan facts, share link, calendar (.ics)** (`PlanBriefService`, `FinalPlanService`).
- **Event offer totals** (`EventOfferService`): calculated on the server from package and feature prices.

## How an AI answer is made safe

1. **Bounded attempts.** Each call tries the main model, then a backup model
   (`Ai:Groq:Models` = `openai/gpt-oss-120b`, `qwen/qwen3.8-27b`). Each attempt has at most 8 s, and the
   whole call at most 15 s.
2. **Validation** (`AiResponseValidator`, `WishLabels`). The answer must be JSON with known fields and
   values only. A wish can only become attributes of `WishCatalogue`. Text must be short, with no links, phone numbers or
   emails. Anything unsafe is replaced.
3. **Fallback.** If both models fail or the answer fails validation, the template or rule answer is used.
   The feature never breaks.
4. **Limits.** Per-user hourly quotas (`AiQuota`): plan sentence 10, wish reading 30, listing draft 10,
   compromise 20. They are kept in memory and reset when the app restarts.
5. **Saved once.** The top 3 is generated once per room and saved with `RankedBy` (`rules`; older
   results can say `groq`). Everyone votes on the same list.
6. **Visible to the admin.** Statistics → AI health keeps three things apart:

   | Shown | Where it comes from | What it does not say |
   |---|---|---|
   | Answers since the app last started: coverage, main and backup model, failed tries | `AiDiagnostics`, memory of this server | whether an answer was right |
   | Submitted wishes of the last 7 days: read and kept, or picked by hand | the database, totals only | what anybody wrote |
   | Accuracy | not on the page: measured separately in `ai-benchmark.md` | |

## Accuracy and limits (measured 26 Dec 2026, details in [ai-benchmark.md](ai-benchmark.md))

- Reading wishes, on 24 wishes kept apart from the instructions: precision 97%, recall 100%. On the main set of 46: 94% and 96%. Never the wrong side.
- The main model often answers **429 (rate limit)** on the free plan. The backup model then answered every time, 28 of 28.
- The sets are small and labelled by us. Real people write in more ways than our examples.

