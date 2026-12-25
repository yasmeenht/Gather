# Final backend handoff for Codex (C11, X17)

23 Dec 2026. Reviewed: `7f4b356`, `30c0f0c`, `fbc1956` and the final batch `0a07420`, all merged into `claude/batch15`. Claude changed no backend file.
**No S1, S2 or S3 defect is open.** The two points below do not block personal testing or the presentation.

## Open

| # | Sev. | What happens | Where | Suggested fix |
|---|---|---|---|---|
| H7 | S4 | Changing any eligible place while a top 3 is being made asks the manager to try again | `RecommendationService` | Compare only the chosen places |
| H5 | S4 | A wish is sometimes only partly understood | `WishReader` | Measure with `TestData/wishes-heldout.json` when the AI limit allows |

## Fixed and checked

| Finding | How it was checked |
|---|---|
| **R20-01, S2: account takeover.** A stranger signed up first with somebody's address; after the owner confirmed it, the stranger's password opened the account | Reproduced in the browser on `7f4b356`. On the final code the stranger is refused and the owner's password works |
| R21-01, R21-02 hidden listing | Browser: name shown, owner asks for a review, admin sees it and restores with a reason, owner notified |
| R21-03 name from a stranger's sign-up | The code page asks for the name; that one is saved |
| R21-04 answer codes | Withdraw and confirm at the same moment: the later one gets 409 |
| R7 long method | Split by partner type |
| R19-01 fairness percentages | API and page: one neutral sentence |
| R19-02 admin control of partners | Browser: suspend, restore and hide, with a reason, and refused to members |
| R19-03, R19-04 public demo data, empty fields | File gone from the public folder; fresh installation |
| R20-02 withdrawn or declined | The page names each |
| R18-02 to R18-05 | Browser and unit tests |
| Withdraw and confirm at the same moment | Four tries in both orders: exactly one won each time |

Earlier: R17-01 to R17-14, R18-01, R2, R3, R5. By design: R8.

## External verification still pending

- **Jitsi Meet (X06):** needs an approved protected host, verified admission rules and a real two-person browser call.
- **Weekly digest and real email (X06 / X05):** schedule and delivery logic passed with simulated mail. A real SMTP account and approval for a mailbox test are pending.
