# Claude's review of Codex's backend (C11)

22 Dec 2026. Read: request, offer, matching, AI and album services at `e0fb4ce`, and Codex's six committed changes up to `617bdc5` on `codex/day-v2`
(services only; uncommitted work was not read). No backend file was changed and Codex's branch was **not run or merged**. Line numbers are for `e0fb4ce`.

## Good, keep it

- Locks, a second check inside the transaction, and a database rule behind it: `FinalPlanService`, `EventOfferService.AcceptAsync`, `RequestService.MoveAsync`.
- An offer is accepted only in the version the manager read.
- New on Codex's branch: a share message is never cut in the middle of a link; the plan and recap caches change when their facts change; AI diagnostics store
  only counts.

## Must fix

None found.

## Should fix

| # | Where | Finding | Suggestion |
|---|---|---|---|
| R1 | `RecommendationService.cs:257` | In an AI ranking the match percentage is the model's own points. `AiResponseValidator` checks only that a part is between 0 and its maximum, so the model could give 0 for dates that fit perfectly | Decide on purpose. Either show the rule score and let the AI choose only the order, or fix the factual parts (dates, hours, city) to C#'s value |
| R2 | `RecommendationService.cs:366`, `PlanBriefService.cs:113` | Price 0 is shown as "From 0 JD" | H1 in [regression-1.md](../reports/regression-1.md) |
| R3 | `RequestService.CreateAsync` | For a restaurant or guide any future date and time is accepted, even one that differs from the locked plan | Confirm whether that is wanted; if not, compare with the plan |
| R4 | `AiRanker` prompt | The model is asked for reasons that are never shown | Remove them from the request: shorter answers use less of the limited quota |

## Nice to have

| # | Where | Finding |
|---|---|---|
| R5 | `EventOfferService.AcceptAsync` | The manager who accepts also gets "The event plan is locked". `FinalPlanService` leaves the actor out |
| R6 | `RecommendationService.cs:22` | "This opens on Day 7" is a leftover development note |
| R7 | `RequestService.CreateAsync` | About 90 lines of checks for four partner types. A small method per type would be easier to read |
| R8 | Codex branch, `WishText.PreferencesOnly` | Dropping sentences by pattern can also drop a real wish. It is described as an extra defence, which is right; keep it out of accuracy claims |

## Update, Batch 15

Codex's work through `617bdc5` is now merged on `claude/batch15`, built and tested (435 unit tests, full browser regression). No conflict, no
new "must fix". R1 is being handled in Codex's Batch 15. R2–R8 are still open.

## Update, scoring (`98ffffc`)

Read, merged and tested. Good: one calculation for every place, the AI limited to six numbers, less data sent to the AI, and all
places compared again before saving. R1 and R4 are fixed. No "must fix". New small points: H6 and H7 in [regression-3.md](../reports/regression-3.md).

## After Codex finishes (done in Batch 15)

`docs/ai-features.md`, `docs/recommendation-scoring.md` and `docs/testing.md` describe `e0fb4ce`. After merging, update the test count, the Arabic results and
the AI health fields.
