# Final backend handoff for Codex (C11, X17)

23 Dec 2026. Reviewed: `7f4b356`, `30c0f0c` and `fbc1956`, all merged into `claude/batch15`. Claude changed no backend file.
**No S1 or S2 defect is open.** None of the points below blocks personal testing or the presentation.

## Open

| # | Sev. | What happens | Where | Suggested fix |
|---|---|---|---|---|
| R21-01 | S3 | A listing hidden by an admin can never be shown again, and the review its owner asks for reaches nobody: no admin answer contains `ReviewRequestedAt` | `AdminPartnerModeration` | Return `reviewRequested` in the listing rows, and a "show again" action with a reason |
| R21-02 | S4 | The listing rows for the admin contain a kind and a number, but no name | `AdminListingRow` | Add `title` (the page already shows it when it exists) |
| R21-03 | S4 | If a stranger starts a sign-up with somebody's address, the owner's confirmed account keeps the stranger's *name*. The password is safe | `AccountService.RegisterAsync` | Replace `FullName` when an unconfirmed address signs up again |
| R21-04 | S4 | Withdrawing against a request that is being confirmed answers 409, the other way round 400 | `RequestService` | Use 409 for both |
| H7 | S4 | Changing any eligible place while a top 3 is being made asks the manager to try again | `RecommendationService` | Compare only the chosen places |
| R7 | S4 | `RequestService.CreateAsync` is one long method for four partner types | `RequestService` | One small method per type |
| H5 | S4 | A wish is sometimes only partly understood | `WishReader` | Measure with `TestData/wishes-heldout.json` when the AI limit allows |

## Fixed and checked

| Finding | How it was checked |
|---|---|
| **R20-01, S2: account takeover.** A stranger signed up first with somebody's address; after the owner confirmed it, the stranger's password opened the account | Reproduced in the browser on `7f4b356`. On the final code the stranger is refused and the owner's password works |
| R19-01 fairness percentages | API and page: one neutral sentence |
| R19-02 admin control of partners | Browser: suspend, restore and hide, with a reason, and refused to members |
| R19-03, R19-04 public demo data, empty fields | File gone from the public folder; fresh installation |
| R20-02 withdrawn or declined | The page names each |
| R18-02 to R18-05 | Browser and unit tests |
| Withdraw and confirm at the same moment | Four tries in both orders: exactly one won each time |

Earlier: R17-01 to R17-14, R18-01, R2, R3, R5. By design: R8.

## Still to be built by both, when the information arrives

- **Zoom (X06):** needs an account, its guide, and a decision on who creates the meeting.
- **Weekly digest (X06):** needs recipients, day and content, and real email.
- **Real email (X05):** the code is ready; it needs an SMTP account and one test with a real mailbox.
