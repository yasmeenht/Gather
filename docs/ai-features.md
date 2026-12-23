# Gather's AI features in one page

**Rule of the whole app: AI proposes, C# decides.** C# finds the facts, filters, scores and saves. The
AI only suggests weights within limits, sorts text into labels, or words things, and every answer is checked before anyone sees it.

How the numbers work: [recommendation-scoring.md](recommendation-scoring.md).

## Real AI features (they call Groq)

| Feature | Where on the site | What it does | Service | Sent to the AI | Fallback if the AI fails |
|---|---|---|---|---|---|
| **Top 3 priorities** | Top 3 page (`recommendations`), "Why these options" | From the wishes, suggests how much each of the six parts should count, at most 5 points away from C#'s value. **C#** gives every point, the order and the reasons | `AiRanker` (via `RecommendationService`) | The six group maximums and the wishes, with names and contact details removed and without saying who wrote them. Not sent: names, budgets, places, prices, scores | `RuleRanker` with C#'s own maximums (`RankedBy = rules`). If nobody wrote a wish the AI is not called |
| **Wish reading** | Preferences page, "anything else?" box, shown as chips | Turns a free-text wish into labels such as `budget: medium` | `WishReader` | Only the wish text, wrapped as untrusted input | No labels; the member's own form answers still count |
| **Plan in a sentence** | Create page, step 1 | Reads "dinner in Amman next Friday" into type, city and dates for the wizard | `PlanSentenceReader` | The sentence plus today's date and weekday | The wizard stays empty; you fill it in by hand |
| **Compromise assistant** | "Combine" page while answers come in, and on the Top 3 page, manager only | Words the general problems C# found ("no shared time", "fewer than three options") | `CompromiseWriter` (facts from `ConflictFinder`) | Problem ids and types. No names, budgets, diets or counts of people | C# template sentences |
| **Final-plan brief** | Final plan page, "Share the plan" | Friendly wording for the share message | `PlanBriefService` | Only *which* facts exist. The facts themselves and all names stay on the server | Template text. Date, place, map link, total and calendar file always come from C#. Dietary needs are not in the text |
| **Memory recap** | Gallery (shared album) of a completed Gather | A two-to-three-sentence memory of the outing | `MemoryRecapWriter` | Only whether captions and photos exist and how many people came. C# fills in names, place and date | Template recap |
| **Listing draft** | Partner hub, listing wizard | Drafts a tagline, description and tags | `ListingDraftWriter` | The partner's own public listing fields, notes with contact details removed, and the allowed tags | Empty draft; the partner writes it |
| **Report triage** | Admin → Reports → open report | Suggests a severity for the admin (only a suggestion) | `ReportTriage` | The kind of item and the reporter's reason, without contact details. No names or ids | No suggestion is shown; the admin decides |
| *Describe-it search (Q10)* | *switched off for this release* | — | `DescribeSearch` | — | — |

## Deterministic C# (no AI, always the same answer)

- **Candidate search** (`CandidateService`, SQL): city, strict budget with required fees, opening hours or real sessions on days everyone is free, and straight-line distance when a member shares a starting point (`Geography`).
- **Rule scores** (`RuleScorer`): six checks, 0 to 100 points: [recommendation-scoring.md](recommendation-scoring.md).
- **Fairness note** (`FairnessService`): one neutral sentence for the manager before the vote. It depends only on how many options were saved, so it says nothing about anybody. The measurement behind it stays in the database.
- **Conflict finding** (`ConflictFinder`): is there a shared time, and are there enough options. It never says whose answer, or which kind of answer, is in the way.
- **Weights** (`RoomMaxima`): how much each of the six checks counts. No amount from it is shown to the group.
- **Vote counting and ties** (`VoteTally`); anonymous ballots (`VotingService`).
- **Final plan facts, share link, calendar (.ics)** (`PlanBriefService`, `FinalPlanService`).
- **Event offer totals** (`EventOfferService`): calculated on the server from package and feature prices.

## How an AI answer is made safe

1. **Bounded attempts.** Each call tries the main model, then a backup model
   (`Ai:Groq:Models` = `openai/gpt-oss-120b`, `qwen/qwen3.8-27b`). Each attempt has at most 8 s, and the
   whole call at most 15 s.
2. **Validation** (`AiResponseValidator`, `WishLabels`). The answer must be JSON with known fields and
   values only. For the top 3 only six maximums inside the limits are accepted. Text must be short, with no links, phone numbers or
   emails. Anything unsafe is replaced.
3. **Fallback.** If both models fail or the answer fails validation, the template or rule answer is used.
   The feature never breaks.
4. **Limits.** Per-user hourly quotas (`AiQuota`): plan sentence 10, wish preview 30, listing draft 10,
   compromise 20. They are kept in memory and reset when the app restarts.
5. **Saved once.** The top 3 is generated once per room and saved with `RankedBy` (`groq`, `rules`
   or `fake`). Everyone votes on the same list.
6. **Visible to the admin.** Statistics → AI health keeps three things apart:

   | Shown | Where it comes from | What it does not say |
   |---|---|---|
   | Answers since the app last started: coverage, main and backup model, failed tries | `AiDiagnostics`, memory of this server | whether an answer was right |
   | Saved Top 3 rankings of the last 7 days | the database | anything about the other AI features |
   | Accuracy | not on the page: measured separately in `ai-benchmark.md` | |

## Accuracy and limits (measured 22 Dec 2026, details in `ai-benchmark.md`)

- The main model returned **429 (rate limit)** on every call during the benchmark. The numbers below
  are the **backup model only**.
- Wish reading (16 of 20 wishes reached): precision 92%, recall 71%, F1 80%. English and slang were
  read perfectly; **Arabic wishes mostly came back empty**.
- Rankings depend on the same quota. While the demo data was prepared, three rooms were ranked by the
  AI and two used the rule fallback. Both are normal outcomes.
- That run used 20 wishes and the instructions of that time. The set now has 32 (more Arabic and mixed) and the
  instructions changed, so **the current version has not been measured with the real AI**.
- The set is small and labelled by us.
