# Testing

## Automated tests

```powershell
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"
```

- Uses SQLite in memory: no database to prepare, a few seconds to run.
- Latest result on this branch: **419 passed, 2 skipped, 0 failed**. The skipped tests call the real AI and need `GATHER_LIVE_AI=1`.
- **Always keep the filter.** Tests with `LocalDb` in their name create and delete databases on a real SQL Server.
- If Visual Studio is running the app and the build says a file is locked, add `-p:OutDir=<another folder>/`.

| Tests | What they protect |
|---|---|
| `RuleScorerTests`, `RoomMaximaTests`, `FairnessTests`, `Batch10MatchingTests`, `Batch11CityTests` | Filtering and points |
| `AiResponseValidatorTests`, `AiRankerTests`, `AiQuotaTests`, `WishReaderTests` and the other AI tests | Checks, limits and fallbacks, with **simulated** AI answers |
| `VoteTallyTests`, `VotingProjectionTests` | Counting and secrecy |
| `RoomStageGuardTests`, `PlanningLifecycleTests`, `FinalPlanServiceTests` | Room stages |
| `PlanningAuthorizationTests`, `RoleSeparationTests`, `Batch10AccessTests`, `SecurityWiringTests` | Permissions |
| `PartnerLifecycleTests`, `PartnerVisibilityTests`, `Subscription*Tests` | Partners |
| `EmailSecurityTests`, `Batch10MailTests` | Email rules |

SQLite does not support SQL Server's locks, so simultaneous requests are covered only by the `LocalDb` tests and
by the browser runs.

## Browser tests

Batches 10 to 14 used Playwright scripts at 375, 768 and 1440 px, against a **separate** database, port and `App_Data`
folder. The scripts are not in the repository yet. The latest results are in [regression-1.md](regression-1.md).

To test by hand use [regression-checklist.md](regression-checklist.md).

## Two different claims

"Automated checks passed" is not the same as "verified". A task is **Verified** in the tracker only after a person
has tried it.

## Adding a test

Copy the nearest existing test. Arrange the data, call the service, assert **both** the answer and what was saved. For a
bug, write the failing test first.
