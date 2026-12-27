# Security and authorization

The current rules in one place. Background and G-numbers: [reports/security-audit.md](reports/security-audit.md).

## Who may do what

| Action | Visitor | Member | Manager | Partner | Admin |
|---|---|---|---|---|---|
| Public pages, public partner list | ✓ | ✓ | ✓ | ✓ | ✓ |
| Open a room | – | own rooms | own rooms | – | through admin pages only |
| Answer preferences, vote | – | ✓ | ✓ | – | – |
| Invite, find the top 3, open voting, lock, request a partner, withdraw a request | – | – | ✓ | – | – |
| Answer requests, edit a listing, read Insights | – | – | – | own business | – |
| Work in an Event Studio | – | – | the customer of the event | the organiser of that studio | – |
| Approve partners, suspend accounts, partners and rooms, hide a listing, answer reports | – | – | – | – | ✓ |

"Member" and "manager" are roles **in one room** (`room_members`), not account types. Admin is an Identity role.

## The answers the server gives

| Situation | Answer | Why |
|---|---|---|
| Not signed in | the sign-in page | |
| Not a member of this room | **404** | does not reveal that the room exists |
| Member without the right role | 403 | |
| Someone changed it first, for example a vote for an old round | 409 | the page reloads and explains; nothing was saved |
| Too many emails or AI requests | 429 | the page says when to try again |

## Accounts

- The email must be confirmed with a six-digit code. Passwords need 8 characters with an upper-case letter, a lower-case letter and a digit.
- **No password is stored before the email is proven.** Anyone can type somebody else's address into the sign-up form. So the password counts only when it is
  entered together with the code from that inbox; the one from the form is checked and thrown away.
- If the address already has a confirmed account, the page says the same as always and the owner gets a short email.
- Five wrong passwords or codes lock the account for ten minutes.
- Sign-up, "resend code" and forgot-password give the same answer for known and unknown emails. A reset link works once.
- Emails are limited per hour for each sender, address and network, and for one address from one network ([numbers](configuration.md#email)).
  A sign-up over the limit gets a clear message (429) and no account.
- A changed password or a suspension ends other sessions within about **one minute** (the sign-in cookie is rechecked every minute), not instantly.

## Requests and content

- Every POST, PUT and DELETE needs an antiforgery token (a global filter in `Program.cs`).
- Text from users is escaped before it is put in a page.
- Every answer carries a **Content-Security-Policy** (`Middleware/SecurityHeaders.cs`): scripts only from Gather's own files, frames only from the configured call
  server, and no other site may put Gather in a frame. Styles written inside a page are still allowed, because many pages set small values there.
- Outside Development: HTTPS only, HSTS, and only the configured host name.
- Links in emails always use `App:PublicOrigin`, never the address from the request.

## Private data

- **Answers:** the group summary says only how many people have answered and whether a shared time exists. Choices, dietary needs and exact free hours
  of the group are not sent, because in a small group they would point at one person. A member sees their own answers.
- **Votes:** while a round is open the page gets who has voted, never for what. Afterwards only totals.
- **Budgets, scores and distances:** the planning pages and the top 3 answer contain no budget amount, no score and no distance, for the manager too.
  The page says that a limit exists, never what it is.
  A restaurant, activity or guide sees the group size, not a budget. Only an **event** has a budget the organisers can read: the manager typed it for them.
- **Event Studio:** an organiser never sees another studio, its prices or its messages. The server counts every total; a price sent by the browser is ignored.
- **Insights:** a partner sees only totals about their own business. "Chose you" appears after at least five groups, so no single group can be recognised.
- **What can still be concluded:** the prices of the three options. Everyone's limit is at least the highest of them.
- **Hidden notes in photos:** place, time and phone are removed before saving ([privacy.md](privacy.md)).
- **Photos:** album and partner photos go through controllers that check access. A member's own photo is visible to that member, to people who
  share a room, and to admins; everyone else gets 404 and the page shows initials.
- **Video calls:** the room data contains no call address. Joined members ask for it, only from 15 minutes before until 24 hours after the start; the server
  creates a random room name, and the address carries no personal data. Who may enter is decided by the Jitsi server, so Gather accepts only a protected one.
- **Starting point:** never shown to anyone, and neither is the distance measured from it. The page also rounds it to about 1 km before sending.
- **AI:** the top 3 is calculated without AI. Only the text of a wish is sent, to read it, with emails, phone numbers and links removed. No account names, budgets, starting points or places are sent with it. A name that a member types inside the wish is not recognised. See [ai-features.md](ai-features.md).

## Secrets

Connection strings, the Groq key, SMTP and seed passwords live in user secrets or the server's environment.
They must never be committed. `docs/test-accounts.md` is git-ignored.
