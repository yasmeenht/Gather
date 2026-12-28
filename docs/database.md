# Database

66 tables in SQL Server, created by 21 EF Core migrations (`MasterpieceMVC/Data/Migrations`, one per change). Table rules
are in `Data/Configurations`, one file per area. Names in the database use `snake_case`; C# uses `PascalCase`.

You do not need to learn every table. Learn the **room chain** first; the rest hangs off it.

## The room chain

```
users ─< room_members >─ rooms ─< recommendations
              │             │            │
              │             └─< vote_rounds ─< vote_round_options
         preferences                 │
          │        │                 └─< votes  (one per member per round)
 preference_slots  preference_choices >─ preference_options ─< option_tags >─ tags

rooms ─< partner_requests ─< request_messages
                   ├── event_studios ─< event_proposals ─< offer_items   (events)
                   └── session_bookings >── activity_sessions
rooms ── albums ─< photos ─< photo_tags, photo_likes
```

`─<` means "has many". `>─` means "belongs to one".

## Tables by area

| Area | Tables |
|---|---|
| Accounts | `users`, the Identity role, claim, login and token tables, `notifications`, `saved_places` |
| Reference | `cities`, `tags`, `preference_options`, `option_tags` |
| Places | `places`, `place_tags`, `gallery_photos` |
| Rooms | `rooms`, `room_members`, `preferences`, `preference_slots`, `preference_choices`, `preference_wishes` |
| Matching and voting | `recommendations`, `vote_rounds`, `vote_round_options`, `votes` |
| Partners | `partner_applications`, `application_proofs`, `partners`, `partner_subscriptions`, `partner_hours`, `partner_tags`, `partner_daily_stats`, `partner_closed_days`, `partner_seat_windows` |
| Listings | `listings`, `listing_tags`, `menu_categories`, `menu_items`, `activities`, `activity_sessions`, `group_offers`, `tour_packages`, `tour_stops`, `tour_departures`, `guide_places` (older requests only), `partner_services`, `promotions` |
| Event organisers | `event_features` (the catalogue), `event_packages`, `event_settings`, `partner_events` |
| Requests | `partner_requests`, `request_events` (the history), `event_studios`, `event_proposals`, `offer_items`, `request_messages`, `session_bookings` |
| Memories | `albums`, `photos`, `photo_tags`, `photo_likes` |
| Administration | `reports`, `site_settings`, `mail_quota_buckets` |

## Relationships worth explaining

- **`room_members` sits between users and rooms.** It stores the role (manager or member) and the status
  (invited, joined…). A person can be a manager in one room and a member in another, so the role belongs here
  and not on `users`.
- **A preference belongs to a membership**, not to a user: the same person can want different things in different rooms.
- **`listings` is the shared parent** of a menu item, an activity, a tour, a service or a group offer.
  Moderation (visible or hidden) is stored once, on the listing.
- **`partner_requests` serves two flows**: a reservation (restaurant, activity, guide) and an event brief that opens a studio. The `intent` column tells them apart.
- **`recommendations` keeps two scores**: `scores` (what was used) and `rule_scores` (what C# calculated).
  See [recommendation-scoring.md](recommendation-scoring.md).

## Added on 22 Dec 2026 (three migrations)

| Column or table | Meaning |
|---|---|
| `places.mandatory_fee_per_person`, `partners.mandatory_fee_per_person` | A fee everyone must pay. Added to the price before the budget check |
| `preferences.origin_latitude`, `origin_longitude` | A member's optional starting point. The page rounds it to about 1 km |
| `partners.service_city_ids_json` | Cities an event organiser serves. Empty means the home city |
| `vote_rounds.is_tie_revote` | Tells a tie revote from a restart after an option became unavailable |
| `mail_quota_buckets` | Emails sent per sender, recipient and address in a time window. Keys are hashes, not addresses |

Added on 23 Dec 2026 (one migration): `users.weekly_digest_opt_in` (off by default) and `users.last_digest_week`, the last week a member got the summary.
Video calls need no new column: `rooms.meeting_link` holds a secret room key, never the call's real address.

Added on 28 Dec 2026 (one migration): `room_members.pinned_at`, when a member pinned a finished Gather on their profile. Empty means not pinned.

## Kept but not used

| Table | Why it is still there |
|---|---|
| `promotions` | Made for paid visibility. No page writes it (only the deletion of a listing checks that nothing points to it): Gather orders options only by how well they fit the group. Removing it needs a migration and gives nothing back today |
| `guide_places` | Places a guide listed before tours existed. Only older requests point to it |

## Rules the database enforces itself

| Rule | How |
|---|---|
| One ballot per member per round | unique index on `votes (vote_round_id, member_id)` |
| A vote can only be for an option of that round and that room | composite foreign keys |
| One live request per room and partner | `UX_partner_requests_one_live` |
| One pending subscription, one free month per partner | `UX_partner_subscriptions_one_pending`, `UX_partner_subscriptions_one_trial` |
| An email is invited once per room | `UX_room_members_email_once` |
| One set of hours per member and day | unique index on `preference_slots` |
| Booked seats cannot exceed capacity | check constraint `CK_activity_sessions_seats` |
| A cancelled plan is planned again at most once | filtered unique index `UX_rooms_replaces_room_id` |
| Two groups cannot be confirmed on the same restaurant seats | `RequestService.MoveAsync` counts the seats while it holds an update lock on the partner row |

The services check the same rules first and give a friendly message. The database is the safety net when two
requests arrive at the same moment.

## Changing the schema

1. Change the entity and its configuration.
2. `dotnet ef migrations add <Name> --project MasterpieceMVC`, and **read** the generated file.
3. `dotnet ef database update --project MasterpieceMVC`.

Never edit a migration that has already been applied.

## Added with the checked wishes

| Column or table | Meaning |
|---|---|
| `preference_wishes` | A word a member wants or wants to avoid, and whether it came from the member's own text |
| `preferences.wish_checked`, `needs_step_free` | The member checked what Gather understood; the member needs a way without steps |

## Added with guided tours

| Column or table | Meaning |
|---|---|
| `tour_packages` | A tour of a guide: length, price for the group and for each person, whether entry is included, group size, private or fixed dates |
| `tour_stops` | The places of a tour in order, each with an optional note |
| `tour_departures` | A fixed date with its seats. A cancelled date stays, with the reason |
| `recommendations.tour_id`, `departure_id`; the same on `partner_requests` | The tour and date a group chose or asked for |
| `rooms.wants_guide`, `self_guided_by`, `self_guided_at` | The trip looks for a tour, or who decided to go without a guide and when |
| `places.opens_at`, `closes_at`, `closed_weekdays` | Opening hours of a destination. Empty means not known |
| `partners.tour_notice_hours`, `tours_per_day` | How early a group must ask and how many tours the guide leads on one day |

## Added with the Event Studio

| Column or table | Meaning |
|---|---|
| `event_studios` | One per opened request: whose turn it is, the unsent draft of that side, and `stamp`, a number that grows with every change |
| `event_proposals` | One row per sent version: who sent it, the total, the approval time of each side, until when the prices hold, the cancellation text |
| `event_proposals.extra_accepted` | The amount above the budget to which the customer said yes |
| `offer_items.version` | The lines of each version, with the price copied at that moment |
| `event_features.category`, `description`, `image_url`, `available`, `always_included` | The catalogue: `available` is the stock for one day, empty means no limit |
| `event_settings` | Events on one day, smallest order, how long prices hold, the cancellation text |
| `rooms.event_time` | When the event starts. Empty for events from before this change |
