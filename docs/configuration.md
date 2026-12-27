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
| `Matching:Scoring` | default 2 | The scoring version. `1` brings back the earlier calculation ([scoring-comparison.md](scoring-comparison.md)) |
| `Ai:AttemptSeconds`, `Ai:TotalSeconds` | default 8 and 15 | Time limits |
| `Smtp:*` | outside Development | See below |
| `MailQuota:Enabled` | on by default | Limits how many emails can be sent. The approved numbers are in `appsettings.json`. See below |
| `Logging:SlowRequestMs` | default 2000 | A request that takes longer is written to the log |
| `Demo:Password` | demo seeder only | |

## Switching on the parts that wait for something

The details are in the sections below.

| Part | Steps | Finished when |
|---|---|---|
| **Real email** | 1. `dotnet user-secrets set` for `Smtp:Host`, `Smtp:Port`, `Smtp:Username`, `Smtp:Password`, `Smtp:From`. 2. `Smtp:Enabled=true`, and `App:PublicOrigin` = the real address. 3. Register with **one** mailbox of your own | The code arrives and its link opens Gather |
| **Jitsi calls** | 1. Get a Jitsi server where every guest must sign in or be admitted (not `meet.jit.si`). 2. Try it signed out, with a wrong account and with the right one. 3. `Jitsi:Origin=https://…`, then `Jitsi:AccessPolicyVerified=true`. 4. Admin settings: *Jitsi Meet* | Two people talk, and a third without permission stays outside |
| **Weekly digest** | 1. Real email first. 2. `Digest:Run=true`, if wanted `Digest:Day` and `Digest:Time`. 3. Admin settings: *Weekly email digest*. 4. Members switch it on in their profile | One approved mailbox gets one email, and none after a restart |
| **Older photos** | 1. Back up the database and `App_Data`. 2. Run the command on a **copy** and read its list. 3. `--copy` on the copy, check. 4. Only then the live folder | The list says `alreadyCopied`, and drafts are not public |

## Jitsi Meet

Set `Jitsi:Origin` to a dedicated, protected HTTPS Jitsi origin. Turn on `Jitsi:AccessPolicyVerified` only after validating the provider's access controls, then enable **Jitsi Meet** in Admin Settings. Public `meet.jit.si` is excluded. The sample used its public IFrame API with a fixed room name. Gather uses a fresh server-generated identifier and a cross-origin frame, with a new-tab fallback for provider sign-in or browsers that block embedding. Gather never loads the provider's JavaScript into its own origin.

Require authentication for each attendee and a moderator-controlled admission policy that rejects unauthorized identities, including people who already have the URL. Host authentication alone is insufficient because a deployment can still allow anonymous guests. Verify the deployment's authentication or lobby rules with signed-out, wrong-account and authorized sessions. If the provider needs SSO, use the new tab when the framed sign-in is blocked. Use a separate origin and keep Gather cookies scoped to Gather. Consult the [Jitsi authentication guide](https://jitsi.github.io/handbook/docs/devops-guide/authentication/) and [IFrame API reference](https://jitsi.github.io/handbook/docs/dev-guide/dev-guide-iframe/).

Gather releases the URL only to joined members, from 15 minutes before the scheduled start until 24 hours after it. Canceling or replacing the meeting closes the Gather access path. Anyone who already obtained the URL still goes through the provider's admission controls, and an active call must be ended at the provider. No Gather profile information or credentials are forwarded to Jitsi. Confirm camera/microphone allow and deny states and desktop/mobile joining before enabling the feature.

## Email

| Environment | What happens |
|---|---|
| Development | Emails are written to `MasterpieceMVC/App_Data/mail`. Nothing is sent |
| Development with `Smtp:Enabled = true` | Real delivery |
| Any other environment | Always SMTP. The app refuses to start if a setting is missing |

`Smtp:Host`, `Smtp:Port` (465 = TLS from the start, 587 = STARTTLS; nothing else), `Smtp:Username`, `Smtp:Password`, `Smtp:From`.

**Email limit.** Three kinds: `Invitation`, `Verification`, `Reset`. Each needs `WindowMinutes` (1 to 1440), `Recipient` and `Ip`; `Invitation`
also needs `Sender`, the other two also `RecipientIp` (one address from one network, smaller than `Recipient`). When the limit is on, a missing or zero number blocks every email of that kind. These are the **approved** numbers
(per person who sends, per address that receives, per network):

```json
"MailQuota": {
  "Enabled": true,
  "Invitation":   { "WindowMinutes": 60, "Sender": 8, "Recipient": 3, "Ip": 20 },
  "Verification": { "WindowMinutes": 60, "Recipient": 3, "Ip": 12, "RecipientIp": 2 },
  "Reset":        { "WindowMinutes": 60, "Recipient": 3, "Ip": 10, "RecipientIp": 2 }
}
```

What people notice: an invitation over the limit shows a message and the room link still works. A new code or reset link over the limit is
silently not sent. **A sign-up over the limit creates no account and says so** ("Too many requests. Try again later."): with 12 an hour per network, the
13th person on one Wi-Fi is affected. For a class or a demo, raise only `MailQuota:Verification:Ip` for that machine; `start-demo.ps1` does this.

To start counting again on a test machine: `DELETE FROM mail_quota_buckets`.

**Real delivery has not been tested.** Store SMTP credentials in .NET User Secrets for local work or protected environment variables on the host. Configure the verified From mailbox, approved SMTP host, TLS port, username and password. For local real delivery, also set `Smtp:Enabled=true`. Set the trusted `App:PublicOrigin` for links. Keep `Digest:Run=false` for the initial smoke test. Use one approved mailbox and confirm delivery, sender identity and the link origin before enabling scheduled mail.

### Weekly digest

Deploy the `WeeklyDigestPreferences` database migration after backing up the target. Members opt in via Profile Settings. Enable **Weekly email digest** in Admin Settings and set `Digest:Run=true` on the scheduler host. Configure `Digest:Day` (default `Sunday`) and `Digest:Time` (default `09:00`, 24-hour format). The clock is always Asia/Amman. Development uses the existing file-capture transport unless real SMTP is explicitly enabled.

The digest includes upcoming plans and, if **Email me when it’s my turn** is enabled, pending invitations, votes and personal next actions. It is skipped for empty summaries, inactive or unconfirmed accounts, administrators and during maintenance. A worker checks every five minutes with a 24-hour catch-up window. The database claims each member's week before SMTP. This prevents duplicate delivery after restarts or concurrent runs. A claimed send that fails or has an ambiguous SMTP result is skipped for that week.

### Legacy partner photos

Partner photos uploaded before 20 Dec 2026 were stored in a public folder. New photos are private from the start. An installation that still has old
photos can copy them to private storage with the steps below. A new installation does not need this.

1. Back up the database and take a versioned copy of both legacy and protected photo trees. Restore the database into a separate LocalDB database named `Gather_Tests_<32-character GUID>`. Use fresh staging directories named `legacy-hub` and `protected-hub` under one staging root. Copy the respective photo snapshots into them.
2. Set `GATHER_LEGACY_PHOTO_COPY_DB` to that LocalDB copy only. Run `dotnet run --project MasterpieceMVC -- --prepare-legacy-hub-photos <staging-root>` and keep its JSON inventory beside the backups. Inspect every `unverifiedOwner`, `unsupported` and `conflict`; verify ownership before any exception is handled. Exit 2 means a destination content conflict. Dry-run makes no writes.
3. On those copies only, repeat with `--copy` and rerun the dry-run. Valid copied files should become `alreadyCopied`; unknown files stay in staging for review. The tool never overwrites a destination, deletes an original or edits a database. Check owner, authorized reviewer, public listing and forbidden anonymous access for drafts.
4. Get separate approval before promoting verified protected files to live storage. Keep the manifest and the pre-rollout snapshot. For rollback, remove only copies listed as newly added by the rollout and restore the protected snapshot if needed. Leave legacy files and the authorized photo route in place. The route can still serve eligible legacy originals without exposing draft photos through static files.

## Demo environment

The prepared demonstration has its own folder, database (`GatherFinalDemo`) and port (5300): [demo-guide.md](demo-guide.md).
How it differs from development and testing: [testing.md](testing.md#three-environments-never-mixed).

## Deployment

**Gather has no public production deployment.** Before that, someone must:

1. Provide a server with .NET 10, SQL Server and an HTTPS certificate.
2. Set every setting marked "always" plus SMTP, and test a real mailbox.
3. Apply the migrations to the production database from a reviewed script (`dotnet ef migrations script --idempotent`).
4. Keep `App_Data` (photos, application documents) on storage that is backed up and survives a new release. It is outside Git.
5. Keep the Data Protection keys between releases, or everyone is signed out.
6. Stay on **one** server: AI limits, AI caches and the mail cooldown are kept in that server's memory.
7. Move older photos to private storage ([above](#legacy-partner-photos)).

### Is it healthy?

| Address | Says "Healthy" when |
|---|---|
| `/health/live` | the program runs. Restart it when this fails |
| `/health/ready` | the database answers, no migration is missing, and `App_Data` can be written. Send no visitors when this fails |

Both answer with one word, so they tell an outsider nothing. They also work over HTTP inside the network and during maintenance.

### Logs

In Production each line is JSON with the time in UTC. A failed request has one line with a **reference**; the visitor sees the same reference on the error page, so a report can be found
at once. Logs contain ids, never names, emails or full addresses.

The demo commands (`--import-demo-providers`, `--seed-demo`, `--open-demo-partners`, `--seed-history`) are for Development only.
