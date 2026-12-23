# Batch 13 report: solo implementation (22 Dec 2026)

Branch `finish/day-v2`. Recovery branch `backup/finish-day-v2-before-batch13` (at c9ace65, before the merge).
Nothing was pushed; no commit has a co-author trailer. Rooms 20–22, their saved recommendations, the
development LocalDB, the tracker and its localStorage were not touched. Every browser run used
separate SQL Server databases (`GatherBatch11Test`, `GatherBatch13Rehearsal`, `GatherBatch13FreshEf`).

"Browser" below means automated Playwright runs, not Yasmeen's own manual testing.

## Commits

| Commit | Task | What |
|---|---|---|
| f6320a9 | — | Merge Codex through 85a21f4 (SQL-side city, price and visit checks; bounded AI attempts; wish metrics; timeout and backup recovery) |
| df61c47 | Event sharing | Share message and all-day calendar from the accepted offer |
| 3f7575f | Event city, guide name | Event rooms choose their city; guides may give a public or business name |
| fd745f9 | X15 | AI health: backup-model use, replaced reasons, current setup (never the key or model names) |
| 32dbe67 | X07 | Admin sidebar labels from 900 px, Partners icon, one-row filters, readable answers, photo fallback, table scroll hints |
| 89de0ab | Q12 | Partner workspace notices share one banner |
| f518d31 | Q13 | Profile labels centred on planning; compact empty photo strip |
| 94c2c7f | C08 | Signed-in home bar and profile tabs fit 375 px |
| 6e9304e | X18 / X19 / C16 | README, AI benchmark, backend explainer, fresh-install result, changelog |
| 4079107 | X16 | Remove unreachable event branches in the create wizard |
| 8edd85f | X16 | Remove 22 unreachable member views from the admin prototype bundle; logout goes to the real login page |

## Test results

| Check | Result |
|---|---|
| Solution build | 0 warnings, 0 errors |
| Unit tests (`FullyQualifiedName!~LocalDb`) | 419 passed, 2 skipped, 0 failed (418 after the merge, +1 event plan test) |
| JavaScript parse check | 65 files, 0 errors |
| Demo rehearsal on a copy of the demo database | all four scenarios passed; the original demo database untouched |
| Guide journey (t12) | 38/38 |
| Events journey (t13) | 34/34 |
| Admin / organiser / profile UI (t16) | 10/10 |
| C08 responsive sweep: 12 member pages × 375/768/1440 (t17) | 43/43 |
| Admin pages after the cleanup, including logout (t18) | 13/13 |
| Partner and admin journey (t09) | 24/25; the failure is test data (see below) |
| C16 fresh install | registration 14/14; full cycle 66/70, the 4 failures are outdated test expectations (docs/fresh-install.md) |
| Live AI wish benchmark | backup model only, main model rate-limited (docs/ai-benchmark.md) |

Known test-side failures, none of them product faults:
- t09 "find dee in admin users": it reads only page 1 of `/admin/api/users`, and the test database
  now has more users than one page.
- t02 on the fresh database:
  - the city list now has a "Choose a city" placeholder;
  - the rooms page shows member avatars, not a "4 joined" count;
  - completing a plan before its day is correctly refused;
  - the console errors are the 4xx answers the negative access checks provoke on purpose.

## Business cycles: automated coverage

| Cycle | Unit tests | Browser journeys |
|---|---|---|
| BC01 Accounts | AccountSecurity, EmailSecurity, AdminSeeder | t01, C16 |
| BC02 Profile and dashboard | HomeNavigation (thin) | t02, t17 |
| BC03 Create | PlanSentenceReader, Batch11City, DayFiveInput | t02, t13 |
| BC04 Invitations | InvitationPrivacy, RoomInvitationRules, InvitationLink | t02, t05 |
| BC05 Preferences | PreferencesViewModel, WishReader, WishPreview | t14 |
| BC06 Top 3 and AI | RuleScorer, AiRanker, AiResponseValidator, Batch10Matching, RecommendationWhy | t03, t06 |
| BC07 Voting | VoteTally, VotingProjection, RoomStageGuard | t02 |
| BC08 Final plan | FinalPlanService, PlanBrief | t02, t13 |
| BC09 Requests | PartnerLifecycle, Batch12Reliability | t12 |
| BC10 Event rooms | PartnerLifecycle, PlanBrief (event) | t13 |
| BC11 Partners | PartnerVisibility, Subscription*, ListingDraft, HubPhotoSecurity | t09, t12, t13 |
| BC12 Messages and notifications | Batch10Mail (thin) | t09, t12 |
| BC13 Gallery and memories | MemoryRecap, HubPhotoSecurity | t11 |
| BC14 Administration | AdminWiring, AdministratorSettings, ReportTriage, AiHealth, SubscriptionStats | t09, t15, t18 |
| BC15 Security and roles | RoleSeparation, PlanningAuthorization, Batch10Access, SecurityWiring | t09, t10 |

Weakest: BC02 (dashboard grouping is checked only in the browser) and BC12 (bell and inbox have
little unit coverage). Both are covered, but thinly.

## For Codex to review when it returns

1. `PlanBriefService.EventFactsAsync` (df61c47). It finds a confirmed offer without filtering on
   intent, because acceptance changes the intent from "brief" to "reservation". It looks the city up
   separately because the partner's `City` navigation is required, and test partners have none.
2. `PartnerApplicationService`: guides get `Clean(form.Business) ?? owner`; other types are unchanged.
3. `AiHealthService` gains an `IOptions<AiOptions>?` constructor parameter (optional, so the existing
   wiring works). Please confirm the backup and replaced-reason counts match the `RankNote` wording you write.
4. The two X16 removals (4079107, 8edd85f). `prototype.css` still holds styles for the removed member
   views: a further, careful CSS cleanup is possible.
5. The live benchmark found that the main model was rate-limited on every call, and that Arabic wishes
   came back empty. Worth checking when the quota resets.

## Pending decisions (not invented in code)

- Budget privacy in two-person rooms (the other member can work out your budget from the group limit).
- Whether event briefs go only to organisers in the room's city. The city is now recorded; who
  receives the brief is unchanged.
- Avatar visibility (G-10), email quota (G-11), unavailable-recommendation recovery.
- "Offers & replies · N" counts conversations, not replies.

## Still open

- Q10 Describe-it search stays disabled.
- Zoom and the weekly digest are still required, waiting for their guides.
- Real SMTP credentials and the legacy photo migration are tracked separately.
- Yasmeen's own manual pass of C16 (docs/fresh-install.md step 5) and of the Batch 13 screens.
- README "Why I built it this way" and "Credits" sections are for Yasmeen to write.
