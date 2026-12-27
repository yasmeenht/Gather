# Known limitations and open work

## Required, blocked from outside

| | What exists | What is missing |
|---|---|---|
| Real email, SMTP | Code, checks and settings | An SMTP account and a test with a real mailbox. No message was ever sent |
| Video calls with Jitsi | Complete, switched off until a protected host is set | A protected Jitsi server, checked admission rules and a real call between two people. Until then managers paste their own meeting link |
| Weekly digest | Complete, switched off. Tested with emails written to files | Real email, then the two switches in [configuration.md](configuration.md#weekly-digest) |

## Not finished

- **Older partner photos:** an installation with photos from before 20 Dec 2026 must copy them to private storage once ([configuration.md](configuration.md#legacy-partner-photos)).
- Describe-it search is built but switched off. There is no public production deployment, only a protected demonstration copy with invented data.
- **Personal data:** no closing of an account, no download of one's data and no end dates yet. The open decisions are in [privacy.md](privacy.md).
- **Accessibility:** checked by script and keyboard, not with a screen reader or with people who use one ([accessibility.md](accessibility.md)).
- The health addresses and logs exist, but nothing watches them: that needs a server first.

## AI

- The AI reads most wishes correctly, not all: 97.2% precision and 100% recall on 24 wishes that were never used to improve it. The set is too small for a general claim. Results: [ai-benchmark.md](ai-benchmark.md).
- The free Groq limit is reached easily. Rule and template answers are then normal.
- Equal scores are common when places are similar. They are ordered by date, time and name.
- Limits and caches are in memory: they reset on restart and are not shared between servers.

## Planning

- Distance is a straight line, never travel time, and needs map coordinates. The imported demo places have none, so a chosen
  distance filters nothing there. The map on the final page is an illustration with a link to the real one.
- Preferred areas match the known spellings of the current places. A new spelling must be added to `Geography.AreaAliases`.
- A saved option that no longer fits shows "No longer available", and a changed price is shown beside the saved one. Saved results are not changed.
- No payment is taken anywhere; subscriptions are activated by an admin.

## Code

- The pages are drawn by Razor. JavaScript is left for movement, dialogs and for changing one part of a page without a reload
  (`gather-forms.js`). Without JavaScript the forms still post, but dialogs and those partial updates do not work.
- Many views still set small styles inside the page, so the security header must allow inline styles (not scripts).
- Example photos of places come from Unsplash when no local copy exists; those pages need the internet for the picture.
- The table `promotions` exists but no page uses it. It stays, because a paid place in the list would work against fair suggestions ([database.md](database.md)).
