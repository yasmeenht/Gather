# Final backend handoff for Codex (C11, X17)

23 Dec 2026. Reviewed: `20c50ab`, merged into `claude/batch15`. No backend file was changed by Claude.
**No S1 or S2 defect is open.** Everything below can wait until after the demo.

## Open

| # | Sev. | What happens | Where | Suggested fix |
|---|---|---|---|---|
| R19-01 | S3 | The fairness answer still sends the average and lowest fit of every option to the manager. They include a budget check, so in a small room they say something about private budgets. The page no longer shows them | `AiApiController.Fairness`, `FairnessDto` | Send only `sentence` and `someoneAlwaysCompromises` |
| R19-02 | S3 | An admin cannot list all partners, suspend one or hide a listing without a report. Today: reject an application, refuse a subscription, suspend the owner's account, or answer a report | `Areas/Admin` | Decide whether it is needed. If so: a list, and suspend/restore with a reason |
| R18-02 | S3 | Inviting somebody who is already in the room uses one of the manager's eight invitations, because the limit is taken before that check | `RoomService.InviteEmailAsync` | Move `quota.TakeAsync` after the "already in" check |
| R18-03 | S3 | The owner of an existing account is not told that somebody tried to sign up with their address | `AccountService` | Send them a short email, with the page unchanged |
| R19-03 | S4 | `--import-demo-providers` reads `wwwroot/assets/providers-data.js`, a public file that no page uses | `DemoProviderImporter` | Move it to `Data/` as JSON |
| R19-04 | S4 | The partner workspace answer still has the always-empty `packages`, `programs`, `departures` | `HubService` | Remove them |
| R18-05 | S4 | `EmailAlerts`, `AutoReply` and `ShowPrices` are saved but never used | `Partner`, `HubService`, `HubSettingsInput` | Remove them, or build them |
| H7 | S4 | Changing any eligible place while a top 3 is being made asks the manager to try again | `RecommendationService` | Compare only the chosen places |
| R7 | S4 | `RequestService.CreateAsync` is one long method for four partner types | `RequestService` | One small method per type |
| H5 | S4 | A wish is sometimes only partly understood | `WishReader` | Measure with `TestData/wishes-heldout.json` when the AI limit allows |

**By design, not defects:** R18-04 (the same neutral text for a locked account and a wrong code) and R8 (dropping sentences by pattern is only an extra defence).

## Fixed by `20c50ab` and checked

R17-01 to R17-14, R18-01, R2, R3 and R5. R17-09 is reduced: one network can use only two of an address's three emails an hour.

| Rule | How it was checked |
|---|---|
| No score, budget or distance in the recommendation answers | browser and API |
| Area names such as "Downtown" match the real places | unit tests, browser |
| Trips compare regions | unit tests |
| Reservations check the date, the time and today's price again | unit tests, browser |
| Free entry must be confirmed by an admin | browser |
| Sign-up over the limit says so and creates no account | see [regression-7.md](regression-7.md) |

## Still to be built by both, when the information arrives

- **Zoom (X06):** needs an account, its guide, and a decision on who creates the meeting.
- **Weekly digest (X06):** needs recipients, day and content, and real email.
- **Real email (X05):** the code is ready; it needs an SMTP account and one test with a real mailbox.
