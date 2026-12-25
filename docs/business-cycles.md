# The 15 business cycles

Each cycle is one thing a person can do from start to finish. "Main code" is where to start reading.

| # | Cycle | What happens | Main code | Who is notified |
|---|---|---|---|---|
| BC01 | Accounts | Register → code by email, entered together with the password → signed in. Five wrong tries lock the account for ten minutes. Reset by a one-time link | `AccountController`, `AccountService` | email only; the owner, when somebody signs up with their address |
| BC02 | Profile and dashboard | Every room appears in exactly one section, with one next action | `ProfileService`, `DashboardController`, `RoomStageInfo` | |
| BC03 | Create a room | Name, type, city, dates. Optional: describe it in one sentence | `RoomService.CreateAsync`, `RoomsController` | |
| BC04 | Invitations | By link, email or user. Accept, decline, remind once, or continue without pending people | `RoomService` | invited person; reminded person |
| BC05 | Preferences | Days, hours, budget, choices, a wish. Locked after submitting | `PreferenceService` | |
| BC06 | Top 3 | The manager finds matches once everyone has answered. Saved once. The group sees the order and facts, never points or budgets | `RecommendationService`, `CandidateService` | the other members |
| BC07 | Voting | One secret ballot each. Totals appear only after the last vote. A tie can be revoted. If an option becomes unavailable, the manager can restart with the rest | `VotingService` | members, when voting opens |
| BC08 | Final plan | The manager locks the winner; share text and calendar file. Completed after the day | `FinalPlanService`, `PlanBriefService` | the other members |
| BC09 | Reservations | The manager asks a restaurant, activity or guide. The date and time are the locked ones (an activity uses its session) and cannot be edited. They confirm, or decline with an optional reason that the group can read. Until then the manager can withdraw the request | `RequestService` | partner, then all members; the partner, when it is withdrawn |
| BC10 | Event offers | Brief → organisers send priced offers → the manager accepts one version | `EventOfferService` | organisers, then members |
| BC11 | Partners | Apply → admin approves or rejects with a reason → subscription → listing → publish | `PartnerApplicationService`, `SubscriptionService`, `ListingService` | the partner |
| BC12 | Messages and notifications | One conversation per request; the bell shows unread items | `ConversationService`, `NotificationService` | the other side |
| BC13 | Memories | Shared album, tags, likes, recap, archive, report a photo | `AlbumService`, `MemoryRecapWriter` | |
| BC14 | Administration | Users, rooms, places, reports, settings, statistics; partners: applications, subscriptions, suspend and restore, hide a listing | `Areas/Admin`, `Services/Admin` | the partner, with the reason |
| BC15 | Security and roles | Outsiders get 404, members get 403 on manager actions, admins never join rooms | every service | |

## Status words

**Room:** `setup → prefs → recs → vote → final → done`

**Restaurant seats and offers.** Gather does not know a restaurant's other guests, so the restaurant says how many seats it keeps for Gather and how long
a group stays, with other numbers at special times. A waiting request holds no seats; a confirmed one does. Fewer seats later never remove a confirmed group.
An offer on the whole bill lowers the compared price when the group size, day and arrival time fit. Offers are not added together. Once a request is sent, the
group keeps its discount even when the offer ends.

**Reservation request**

```
new ──► in_progress ──► confirmed ──(partner presses Undo)──► declined
  └───────────┴────────► declined
```

A withdrawn request is also stored as `declined`; the answer has a field `withdrawn` and the page names it. Only `new` and `in_progress`
can be withdrawn. If the manager withdraws and the partner confirms at the same moment, exactly one of them succeeds.

A declined request stays in the history; the manager may send a new one. Confirming an activity books its
seats, and Undo gives them back.

**Event offer:** a brief creates one request per organiser. Sending an offer makes it `in_progress` with version 1;
each change raises the version. Accepting needs the version the manager actually read, otherwise the answer is
409 and the page shows the latest version. Accepting one declines the others.

**Subscription:** a request is `pending` until an admin activates or rejects it. Plans: free month (once per
partner), monthly, yearly. No online payment is taken.

## What differs by room type

| | Restaurant | Activity | Trip | Event |
|---|---|---|---|---|
| Options come from | restaurant partners | open sessions | tours of guides; destinations (`places`) only if the manager chose to go without a guide | offers |
| City | must match the room | must match the room | the room's region, if chosen | only organisers who serve the room's city receive the brief |
| Budget | strict: the lowest budget, required fee included | the same | the same | the event budget guides the offers |
| Distance | straight line, only with a starting point; checked, never shown | the same | not used by the page | not used |
| Time | first shared slot inside opening hours | the exact session | private tour: the first shared time when the guide is free; fixed date: that date | the room's start date, no time |
| Voting | yes | yes | yes | no: the manager accepts an offer |
| After locking | reserve a table | reserve the session | ask the guide of the tour | already confirmed |
| If the partner cancels or refuses | warning on the plan, the manager can plan again | the same | the same | choose another offer |

**Guided tours.** The price a group sees before voting is the full price: the guide, the price per person and every entry fee. A tour with an unknown entry fee is
not suggested. A guide leads one tour at a time. When no tour fits, the page says why, and only the manager can continue without a guide, after a clear question. Every
member is told, and the choice can be undone until the options are saved. If the guide cancels a date, the plan stays readable with the reason, and the manager can plan again.

Results of the latest browser regression: [browser-regression.md](reports/browser-regression.md).
