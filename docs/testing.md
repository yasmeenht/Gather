# Testing

## Automated tests

```powershell
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"
```

- Uses SQLite in memory: no database to prepare, a few seconds to run.
- Latest result on this branch: **432 passed, 3 skipped, 0 failed** (22 Dec 2026, with Codex's `14684a9`). It was 435 before Codex replaced the tests of the old AI reply
  (places, points and reasons) with shorter ones for the new reply (six maximums). The skipped tests call the real AI and need `GATHER_LIVE_AI=1`.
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

Batches 10 to 18 used Playwright scripts at 375, 768 and 1440 px, against a **separate** database, port and `App_Data`
folder. The scripts are not in the repository yet. The latest results are in [regression-6.md](regression-6.md).

To test by hand use [manual-test-checklist.md](manual-test-checklist.md).

## Three environments, never mixed

| | Development | Testing | Demonstration |
|---|---|---|---|
| Purpose | daily work in Visual Studio | automated browser runs | showing the project |
| Database | the LocalDB one in your own settings | a new `GatherBatch…Test` copy each time | `GatherBatch12Demo` |
| Port | 5224 | 5311 to 5323 | 5299 |
| Files (`App_Data`) | in the project | a temporary folder | in the demo folder |
| May be broken or reset | no | yes | only with `restore-demo.ps1` |

Unit tests use none of these: they create SQLite databases in memory.

## Two different claims

"Automated checks passed" is not the same as "verified". A task is **Verified** in the tracker only after a person
has tried it.

## Adding a test

Copy the nearest existing test. Arrange the data, call the service, assert **both** the answer and what was saved. For a
bug, write the failing test first.
