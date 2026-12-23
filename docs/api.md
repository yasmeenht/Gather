# API overview

The pages call these addresses with `fetch`. All answers are JSON. Code: `Controllers/Api/` and `Areas/Admin/Controllers/`.

**Rules for every address**

- Sign-in is needed, except for the three public provider addresses. Admin addresses need the Admin role.
- Every `POST`, `PUT` and `DELETE` needs the antiforgery token. `assets/api.js` (`gatherPost`) adds it.
- Errors are standard problem answers (`title`, `detail`, sometimes `errors` per field) with a status: 400 wrong input · 401 not signed in · 403 not your role · 404 does not
  exist *or* is not yours · 409 somebody changed it first · 429 too many requests.

## Rooms and planning: `/api/rooms`

| Address | Who | What it does |
|---|---|---|
| `GET /` | member | All my rooms with members, stage and next action |
| `GET /invitation`, `POST /join`, `/{id}/accept`, `/{id}/decline` | invited person | Read and answer an invitation |
| `POST /{id}/invite-email`, `/{id}/invite-user`, `/{id}/rotate-code` · `GET /{id}/contacts` | manager | Invite people; replace the link |
| `POST /{id}/members/{memberId}/remind`, `/revoke`, `/remove` | manager | Look after the member list |
| `POST /{id}/continue-without-pending` | manager | Go on without people who have not answered the invitation |
| `POST /{id}/edit`, `/{id}/meeting`, `/{id}/meeting/clear` | manager | Room details and meeting link |
| `POST /{id}/meeting/jitsi` | manager | Schedule a call on the protected Jitsi server (`at`, `version`) |
| `GET /{id}/meeting/jitsi` | joined member | The call's address, from 15 minutes before until 24 hours after the start. Never cached, never part of the room data |
| `GET` / `PUT /{id}/preferences` | member | My own answers. Others only appear without names |
| `GET /{id}/recommendations` | member | The saved top 3, without scores or budgets |
| `POST /{id}/recommendations` | manager | Find the top 3. Works once per room |
| `GET /{id}/voting` · `POST /{id}/voting/cast` | member | The ballot; vote. Totals only after the round closes |
| `POST /{id}/voting/open`, `/revote`, `/reset`, `/recover-unavailable` | manager | Run the vote |
| `POST /{id}/final/lock`, `/{id}/final/complete` | manager | Lock the winner; finish the plan |
| `POST /{id}/rsvp` | member | Coming or not (events) |

## Reservations, offers and messages

| Address | Who | What it does |
|---|---|---|
| `GET /api/rooms/{roomId}/requests` | member | The room's requests: status, `latestReply`, `canWithdraw` |
| `POST /api/rooms/{roomId}/requests` | manager | Ask a restaurant, activity or guide |
| `POST /api/rooms/{roomId}/requests/{requestId}/withdraw` | manager | Take back a request that has no final answer; otherwise 409 |
| `POST /api/rooms/{roomId}/brief` · `GET …/offers` | manager · member | Send an event brief; read the offers |
| `POST /api/rooms/{roomId}/offers/{requestId}/accept`, `/change` | manager | Accept the version that was read, or ask for a change |
| `GET` / `POST /api/requests/{requestId}/messages` | both sides | One conversation per request |
| `GET /api/rooms/{roomId}/threads`, `/api/rooms/threads` | member | Lists of conversations |

## AI helpers: `/api/ai`

| Address | Who | What it does |
|---|---|---|
| `POST /plan-sentence` | member | Reads one sentence and suggests the create form |
| `POST /wish-preview` | member | Shows how a wish was understood |
| `GET /rooms/{id}/plan-brief` | member | Short text about the final plan |
| `GET /rooms/{id}/compromise`, `/rooms/{id}/fairness` | manager | Help when nothing fits; fairness note |
| `GET /albums/{id}/recap` | member | Short album text |
| `POST /describe-search` | – | Q10, switched off |

## Partner workspace: `/api/hub/{partnerId}` (only the owner)

| Group | Addresses |
|---|---|
| Whole workspace | `GET /` |
| Requests | `GET /requests` · `POST /requests/{id}/start`, `/confirm`, `/decline` (optional `reason`, at most 1000 characters), `/undo`, `/offer` |
| Listing | `POST /profile`, `/profile/tags`, `/capacity`, `/hours`, `/setup`, `/listing-draft`, `/publish`, `/unpublish`, `/settings` (`bookingLink`), `/settings/accept-groups` |
| Photos | `POST /gallery/add`, `/gallery/{id}/edit`, `/cover`, `/remove` |
| Restaurant | `GET /menu` · `POST /menu/items/…`, `/menu/categories/…` |
| Activity | `POST /activities/…`, `/sessions/…`, `/sessions/{id}/bookings/add` |
| Guide | `POST /guide-places/…`, `/guide-service` |
| Event organiser | `/packages/…`, `/past-events/…`, `/features/…`, `POST /about`, `GET`/`PUT /service-cities` |
| Offers | `POST /offers/add`, `/offers/{id}/edit`, `/copy`, `/end`, `/delete` |
| Subscription | `GET`/`POST /api/partners/{partnerId}/subscription` |

Becoming a partner: `/api/partner-applications` (`GET /mine`, `POST /`, `POST /{id}/proofs/{kind}`, `GET /proofs/{id}`).

## Member pages

| Address | What it does |
|---|---|
| `/api/me` | Profile, photo, saved places, posts and likes |
| `/api/albums`, `/api/photos` | Shared albums: photos, captions, tags, likes, order, style, reports |
| `/api/notifications` | List, number of unread, mark as read |

## Public

`GET /api/providers`, `/api/providers/event-organizers`, `/api/providers/event-organizers/{partnerId}`: published partners only.

## Admin: `/admin/api`

`/users`, `/rooms`, `/places`, `/partners`, `/reports`, `/dashboard`, `/settings`: lists and details, plus status changes that need a
reason, for example `POST /partners/{id}/listings/{listingId}/hide` and `/restore`. Partner and subscription decisions are ordinary form posts in `Areas/Admin/Controllers/`.

## Not in this list

Pages for signing in, creating a room, and showing photos are ordinary MVC actions in `Controllers/`.
