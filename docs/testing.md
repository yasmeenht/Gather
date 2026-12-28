# Testing

## Automated tests

```powershell
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"
```

- Uses SQLite in memory: no database to prepare, a few seconds to run.
- Latest result: **622 passed, 2 skipped, 0 failed**, and 72 of 72 `LocalDb` tests (28 Dec 2026). The skipped tests call the real AI and need `GATHER_LIVE_AI=1`.
- **Always keep the filter.** Tests with `LocalDb` in their name create and delete databases on a real SQL Server.
- If Visual Studio is running the app and the build says a file is locked, add `-p:OutDir=<another folder>/`.

| Tests | What they protect |
|---|---|
| `GroupScorerTests`, `ScoringComparisonTests`, `RuleScorerTests`, `RoomMaximaTests`, `WeightedRankingTests`, `FairnessTests`, `MatchingRulesTests`, `RoomCityTests` | Filtering and points |
| `AiResponseValidatorTests`, `AiQuotaTests`, `WishReaderTests`, `WishServiceTests` and the other AI tests | Checks, limits and fallbacks, with **simulated** AI answers |
| `SessionTests`, `ActivityInformationTests`, `ReplanTests` | Sessions, bookings by hand, minimum age, planning again |
| `VoteTallyTests`, `VotingProjectionTests` | Counting and secrecy |
| `RoomStageGuardTests`, `PlanningLifecycleTests`, `FinalPlanServiceTests` | Room stages |
| `PlanningAuthorizationTests`, `RoleSeparationTests`, `NotificationAccessTests`, `SecurityWiringTests` | Permissions |
| `PartnerLifecycleTests`, `PartnerVisibilityTests`, `Subscription*Tests` | Partners |
| `EmailSecurityTests`, `SmtpDeliveryTests` | Email rules |
| `TourTests`, `ToursLocalDbTests` | Tour price, the guide's time, going without a guide, and two groups that want the same guide |
| `EventStudioTests`, `EventStudioLocalDbTests` | Turns, prices, approvals, the budget, cancelling, and two confirmations at the same moment |
| `SecurityHeadersTests` | The security header, and that no view contains a script or handler it would block |
| `DirectoryTests` | The public partner list reads only what a page shows |
| `InsightsTests` | Own numbers only, hidden steps, no percentage from a few rows, unknown days |
| `PhotoPrivacyTests` | Uploaded photos lose place, phone and comments, and broken files cause no fault |
| `FinalQaTests`, `WebAppQaLocalDbTests` | What the last QA round found, see [final QA](reports/final-qa-2026-12-28.md) |
| `WebAppLocalDbTests`, `ProductionLocalDbTests` | The **whole application** through HTTP: who may open which page, forms without a token, sign-up, rooms, health, HTTPS, maintenance, a missing database |
| `RestaurantSeatsTests`, `RestaurantSeatsLocalDbTests` | Seats, offers, and two confirmations at the same moment |

SQLite does not support SQL Server's locks, so simultaneous requests are covered only by the `LocalDb` tests and
by the browser runs.

## GitHub

`.github/workflows/ci.yml` runs after every push, on Linux:

1. **Build and rules:** build (a warning is an error), all tests without a server, no model change without a migration, no package with a known security hole.
2. **SQL Server and whole application:** the `LocalDb` tests on a real SQL Server 2022. `GATHER_TEST_SQLSERVER` names the server; each test makes and deletes its own database.
   One test is skipped there, because its tool accepts LocalDB only.

## Browser tests

Playwright scripts open the pages in Microsoft Edge at 375, 768 and 1440 px, against a **separate** database, port and `App_Data` folder. They sign in with
test accounts and change the database directly in places, so they are kept outside the repository on purpose. Latest results: [browser regression](reports/browser-regression.md) and [comparison after the MVC conversion](reports/mvc-conversion.md).

When a page text changes on purpose, change the script's expectation too. Look at the page first: a failed step can also be a real fault.

The list used for manual testing: [manual test checklist](history/reports/manual-test-checklist.md).

## Three environments, never mixed

| | Development | Testing | Demonstration |
|---|---|---|---|
| Purpose | daily work in Visual Studio | automated browser runs | showing the project |
| Database | the LocalDB one in your own settings | a new test database each time | `GatherFinalDemo` |
| Port | 5224 | 5311 to 5324 | 5300 |
| Files (`App_Data`) | in the project | a temporary folder | in the demo folder |
| May be broken or reset | no | yes | only with `tools/demo/restore-demo.ps1` |

Unit tests use none of these: they create SQLite databases in memory.

## Adding a test

Copy the nearest existing test. Arrange the data, call the service, assert **both** the answer and what was saved. For a
bug, write the failing test first.
