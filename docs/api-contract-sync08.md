# SYNC-08 API contract: room voting status in `GET /api/rooms`

Status: implemented. Backend by Codex (c966a96, 013859e), frontend by Claude (9b1bf75), integrated in d2fb86f.
The backend also adds a `voting` summary (round, status, total, voted, hasVoted, nextAction); the frontend reads `voteOutcome` and `members[].voted`.

## The bug

Room 21: the vote page shows 3/3 voted and a winner, but Dashboard and Rooms show "Your vote is needed · 0 of 3 voted · Vote now".

Cause: `RoomQueryService.GetForUserAsync` sets `MemberDto.Voted` with

```csharp
m.Votes.Any(v => v.VoteRound.Status == "open")
```

When the last vote comes in, `VotingService` changes the round from `open` to `decided` or `tied`. From then on no vote is in an
open round, so every member reads `voted: false`. The room stays at stage `vote` until the manager locks the plan, and the room
list has no field that says the round is closed.

## What the frontend needs

Two changes to each `RoomDto` (joined rooms only; `PendingRoomDto` is unchanged).

### 1. `members[].voted` counts the latest round

`voted` is true when the member has a vote in the room's **latest round**, if that round's status is `open`, `decided` or `tied`.
A `reset` round, or an older round before a revote, does not count.

### 2. New field `voteOutcome` (string or null)

| Value | When |
|---|---|
| `null` (or omitted) | Stage is not `vote`, or there is no round yet. |
| `"open"` | Latest round is `open`. |
| `"winner"` | Latest round is `decided`, **or** `tied` after a revote where the higher match score broke the tie (`tieBreak == "match"`). |
| `"revote"` | Latest round is `tied` and it was not a revote yet (the manager can start a revote). |
| `"managerPicks"` | Latest round is `tied` after a revote and the leaders share the same match score (`ManagerPicks == true`). |

Use the same rules as `VotingService.GetAsync`, so the vote page and the room list can never disagree. Reusing that method (or a
small shared helper) is better than copying the logic.

JSON example for Room 21 after all three votes:

```json
{ "id": "21", "stage": "vote", "voteOutcome": "winner",
  "members": [ { "id": "me", "host": true, "joined": true, "voted": true }, { "id": "u7", "voted": true }, { "id": "u8", "voted": true } ] }
```

## Privacy (D6, anonymous ballots)

- Do **not** add who voted for what, counts per option, or the winner's name to `/api/rooms`. Only `voted` (true/false) and
  `voteOutcome`.
- `voted` during an open round is already public today; this change only keeps it true after the round closes.

## Tests to add

1. Open round, 1 of 3 voted: `voteOutcome == "open"`, one member `voted`.
2. All voted, clear winner: `voteOutcome == "winner"`, all `voted`. Same for manager and member viewers.
3. First tie: `"revote"`. Tied revote broken by match score: `"winner"`. Tied revote with equal scores: `"managerPicks"`.
4. After a revote starts, the new open round: `voted` counts only the new round's votes.
5. No option ids, counts or choices appear in the JSON for any case.

## What the frontend does with it (already in `wwwroot/assets/room-actions.js`)

| voteOutcome | Manager | Member |
|---|---|---|
| open / missing | "Your vote is needed · X of Y voted · Vote now" or "You voted · X of Y voted · See voting" | same |
| winner | "Voting closed · Y of Y voted · Lock the final plan" | "Voting closed · Y of Y voted · See results" |
| revote | "It’s a tie · Start the revote" | "It’s a tie · See results" |
| managerPicks | "Still tied · Choose the winner" | "Still tied · the manager is choosing · See results" |

All buttons open the vote page.
