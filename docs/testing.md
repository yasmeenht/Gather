# Testing

## Automated tests

```powershell
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"
```

- Uses SQLite in memory: no database to prepare, a few seconds to run.
- Latest result: **461 passed, 3 skipped, 0 failed** (23 Dec 2026, with Codex's `fbc1956`). The skipped tests call the real AI and need `GATHER_LIVE_AI=1`.
- **Always keep the filter.** Tests with `LocalDb` in their name create and delete databases on a real SQL Server.
- If Visual Studio is running the app and the build says a file is locked, add `-p:OutDir=<another folder>/`.

| Tests | What they protect |
|---|---|
| `RuleScorerTests`, `RoomMaximaTests`, `Batch15ScoringTests`, `FairnessTests`, `Batch10MatchingTests`, `Batch11CityTests` | Filtering and points |
| `AiResponseValidatorTests`, `AiRankerTests`, `AiQuotaTests`, `WishReaderTests` and the other AI tests | Checks, limits and fallbacks, with **simulated** AI answers |
| `VoteTallyTests`, `VotingProjectionTests` | Counting and secrecy |
| `RoomStageGuardTests`, `PlanningLifecycleTests`, `FinalPlanServiceTests` | Room stages |
| `PlanningAuthorizationTests`, `RoleSeparationTests`, `Batch10AccessTests`, `SecurityWiringTests` | Permissions |
| `PartnerLifecycleTests`, `PartnerVisibilityTests`, `Subscription*Tests` | Partners |
| `EmailSecurityTests`, `Batch10MailTests` | Email rules |

SQLite does not support SQL Server's locks, so simultaneous requests are covered only by the `LocalDb` tests and
by the browser runs.

## Browser tests

Playwright scripts open the pages in Microsoft Edge at 375, 768 and 1440 px, against a **separate** database, port and `App_Data` folder. They sign in with
test accounts and change the database directly in places, so they are kept outside the repository on purpose. Latest results: [regression-8.md](regression-8.md).

When a page text changes on purpose, change the script's expectation too. Look at the page first: a failed step can also be a real fault.

To test by hand use [manual-test-checklist.md](manual-test-checklist.md).

## Three environments, never mixed

| | Development | Testing | Demonstration |
|---|---|---|---|
| Purpose | daily work in Visual Studio | automated browser runs | showing the project |
| Database | the LocalDB one in your own settings | a new `GatherBatch…Test` copy each time | `GatherFinalDemo` (older: `GatherBatch12Demo`) |
| Port | 5224 | 5311 to 5324 | 5300 (older: 5299) |
| Files (`App_Data`) | in the project | a temporary folder | in the demo folder |
| May be broken or reset | no | yes | only with `tools/demo/restore-demo.ps1` |

Unit tests use none of these: they create SQLite databases in memory.

## Two different claims

"Automated checks passed" is not the same as "verified". A task is **Verified** in the tracker only after a person
has tried it.

## Adding a test

Copy the nearest existing test. Arrange the data, call the service, assert **both** the answer and what was saved. For a
bug, write the failing test first.
