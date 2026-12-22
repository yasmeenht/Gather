# Configuration, email and deployment

## Settings

Set secrets with `dotnet user-secrets set "<name>" "<value>" --project MasterpieceMVC`. On a server use environment
variables, with `__` instead of `:` (`Smtp__Host`).

| Setting | Needed | Meaning |
|---|---|---|
| `ConnectionStrings:Gather` | always | SQL Server connection; the app will not work without it |
| `App:PublicOrigin` | always | The site's own address, used in emails. HTTPS, except `http://localhost` in Development |
| `AdminSeed:Email`, `AdminSeed:Password`, `AdminSeed:FullName` | first start | Creates the first admin |
| `Ai:Enabled`, `Ai:Groq:ApiKey` | optional | Without a key every AI feature uses its fallback |
| `Ai:Groq:Models` | default given | Main model first, then the backup |
| `Ai:AttemptSeconds`, `Ai:TotalSeconds` | default 8 and 15 | Time limits |
| `Smtp:*` | outside Development | See below |
| `MailQuota:Enabled` | on by default | Limits how many emails can be sent. The approved numbers are in `appsettings.json`. See below |
| `Demo:Password` | demo seeder only | |

## Email

| Environment | What happens |
|---|---|
| Development | Emails are written to `MasterpieceMVC/App_Data/mail`. Nothing is sent |
| Development with `Smtp:Enabled = true` | Real delivery |
| Any other environment | Always SMTP. The app refuses to start if a setting is missing |

`Smtp:Host`, `Smtp:Port` (465 = TLS from the start, 587 = STARTTLS; nothing else), `Smtp:Username`, `Smtp:Password`, `Smtp:From`.

**Email limit.** Three kinds: `Invitation`, `Verification`, `Reset`. Each needs `WindowMinutes` (1 to 1440), `Recipient` and `Ip`; `Invitation`
also needs `Sender`. When the limit is on, a missing or zero number blocks every email of that kind. These are the **approved** numbers
(per person who sends, per address that receives, per network):

```json
"MailQuota": {
  "Enabled": true,
  "Invitation":   { "WindowMinutes": 60, "Sender": 8, "Recipient": 3, "Ip": 20 },
  "Verification": { "WindowMinutes": 60, "Recipient": 3, "Ip": 12 },
  "Reset":        { "WindowMinutes": 60, "Recipient": 3, "Ip": 10 }
}
```

What people notice: an invitation over the limit shows a message and the room link still works. A new code or reset link over the limit is
silently not sent. **A sign-up over the limit creates no account** ([R18-01](review-claude-on-codex-batch17.md)): with 12 an hour per network, the
13th person on one Wi-Fi is affected. For a class or a demo, raise only `MailQuota:Verification:Ip` for that machine.

To start counting again on a test machine: `DELETE FROM mail_quota_buckets`.

**Real delivery has not been tested.** No SMTP account is configured in this project yet.

## Demo environment

The demo runs on its own database (`GatherBatch12Demo`) and port (5299). Steps: [demo-guide.md](demo-guide.md). It does
not touch the development database. How it differs from development and testing: [testing.md](testing.md#three-environments-never-mixed).

## Deployment

**Gather has not been deployed publicly.** Before that, someone must:

1. Provide a server with .NET 10, SQL Server and an HTTPS certificate.
2. Set every setting marked "always" plus SMTP, and test a real mailbox.
3. Apply the migrations to the production database from a reviewed script (`dotnet ef migrations script --idempotent`).
4. Keep `App_Data` (photos, application documents) on storage that is backed up and survives a new release. It is outside Git.
5. Keep the Data Protection keys between releases, or everyone is signed out.
6. Stay on **one** server: AI limits, AI caches and the mail cooldown are kept in that server's memory.
7. Migrate older photos to private storage.

The demo commands (`--import-demo-providers`, `--seed-demo`) are for Development only.
