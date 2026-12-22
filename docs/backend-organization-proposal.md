# Proposed backend organization

**Rows 1 and 2 are done** (`Middleware/`, `Data/Seeding/`). The others are optional and can wait until after the presentation. One step per commit.

The present structure is sound: thin controllers and one service folder per area. The proposal is about names and a few misplaced files, not a redesign.

| # | Now | Proposed | Why | Risk |
|---|---|---|---|---|
| 1 ✓ | `Services/Admin/MaintenanceMiddleware.cs` | `Middleware/` | It is request plumbing, not an admin service | low |
| 2 ✓ | `Services/Accounts/AdminSeeder.cs`, `Data/DemoDataSeeder.cs`, `Data/DemoProviderImporter.cs` | `Data/Seeding/` | All code that creates starting data together | low |
| 3 | `Services/Email/GatherSecurity.cs` | split: email set-up stays, transport security moves to `Middleware/` | The name hides that it also configures HTTPS and hosts | medium |
| 4 | `SubscriptionStats` in `Services/Admin`, `SubscriptionService` in `Services/Partners` | keep both, name the admin one `AdminSubscriptionStats` | One prefix for everything admin | low |
| 5 | Page controllers `DashboardController`, `PartnersController`, `RoomsController` exist both in `Controllers/` and in `Areas/Admin/` | prefix the admin ones with `Admin`, as the admin API controllers already do | Two files with the same name are easy to confuse | medium: the views folder and route names depend on the controller name |
| 6 | `PartnerApplicationsController`, `SubscriptionsController` in `Controllers/Api` | add `Api` before `Controller` | The other nine use that ending | low |
| 7 | DTO records at the top of service files | `Models/Dtos/<Area>/` when more than one file uses them; keep small private ones beside the service | Easier to find what the API returns | low, many files |
| 8 | About 45 `AddScoped` lines in `Program.cs` | one extension method per area, for example `AddGatherPlanning()` | `Program.cs` becomes readable | medium: `SecurityWiringTests` and `AdminWiringTests` must stay green |
| 9 | Tests called `Batch10AccessTests`, `Batch12ReliabilityTests`, `DayFiveInputTests`… | name by subject: `RoomAccessTests`, `ReliabilityTests`, `PreferenceInputTests` | "Batch 10" means nothing to a new developer | low |
| 10 | All tests in one folder | `Rooms/`, `Matching/`, `Ai/`, `Partners/`, `Security/`, `Admin/` | Mirrors `Services/` | low |

**Suggested order:** 9 and 10 (tests only), then 4, 6, then 7, and last 3, 5 and 8.

**Rules while doing it:** move with `git mv`; change names only, never behaviour, in the same commit; run the full tests after every step. Never rename or move files in `Data/Migrations`.
