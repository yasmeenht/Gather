# Final backend handoff for Codex (C11, X17)

23 Dec 2026. Reviewed: `7f4b356`, merged into `claude/batch15`. No backend file was changed by Claude.

## Please put this in the final checkpoint: R20-01 (S2, account takeover)

1. A stranger signs up with somebody else's address and a password. Nothing is confirmed yet.
2. The real owner signs up later. The page says a code was sent, but the **first** password is kept without a word.
3. The owner enters the code. The account is now confirmed, and **the stranger's password opens it**. The owner's does not.

Checked in the browser on `7f4b356`: the stranger's sign-in worked and the owner's was refused.

**Suggested fix, tested in a scratch copy:** [r20-01-signup.patch](r20-01-signup.patch). The newest sign-up replaces
the unconfirmed name and password, and the confirmation asks for that password beside the code. Same public texts, no
migration, 16 of 16 account tests pass, including a new one for this attack. Claude adds the password field to
`Verify.cshtml` when it is in.

Do not end the older code when the password is replaced: the pause between two emails would leave the person without a
working code.

## Open

| # | Sev. | What happens | Where | Suggested fix |
|---|---|---|---|---|
| R19-01 | S3 | The fairness answer still sends the average and lowest fit of every option to the manager | `AiApiController.Fairness`, `FairnessDto` | Send only `sentence` and `someoneAlwaysCompromises` |
| R19-02 | S3 | An admin cannot list all partners, suspend one or hide a listing without a report | `Areas/Admin` | A list, and suspend/restore with a reason |
| R20-02 | S4 | A withdrawn and a declined request both answer "declined", so the page can only say "declined or withdrawn" | `RoomReservationDto` | A field `withdrawn` |
| R19-03 | S4 | `--import-demo-providers` reads `wwwroot/assets/providers-data.js`, a public file that no page uses | `DemoProviderImporter` | Move it to `Data/` as JSON |
| R19-04 | S4 | The partner workspace answer still has the always-empty `packages`, `programs`, `departures` | `HubService` | Remove them |
| H7 | S4 | Changing any eligible place while a top 3 is being made asks the manager to try again | `RecommendationService` | Compare only the chosen places |
| R7 | S4 | `RequestService.CreateAsync` is one long method for four partner types | `RequestService` | One small method per type |
| H5 | S4 | A wish is sometimes only partly understood | `WishReader` | Measure with `TestData/wishes-heldout.json` when the AI limit allows |

## Fixed by `7f4b356` and checked

R18-02 (quota after the "already in" check), R18-03 (the owner gets a note), R18-04 (wording), R18-05 (unused settings no
longer offered), and the seeding and middleware folders. New and checked in the browser: withdrawing a request, a decline
reason, and the saved explanations.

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
