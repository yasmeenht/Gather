# Addresses and actions

Gather uses the ordinary MVC route: `/{controller}/{action}/{id}`. A `GET` action shows a Razor page or a small part of one
(a dialog). A `POST` action saves a form and then redirects to a page (Post/Redirect/Get). In the room pages `{id}` is the room.

**Rules for every action**

- Sign-in is needed, except for Home, Pricing, Account and the public partner pages. Admin pages need the Admin role.
- Every form carries the antiforgery token. Without it a post answers 400.
- Not yours, or not there: 404. Not your role: 403. Anything else that is refused: the same page again, with a message that says why.
- Old addresses (`/pages/….html`) still work: `OldAddressesController` sends them to the new ones.

## A Gather, from start to finish

| Controller | Pages and dialogs (`GET`) | Changes (`POST`) | Who may change |
|---|---|---|---|
| `Dashboard` | `Index` | – | – |
| `Rooms` | `Index`, `Create`, `Details`, `Join`, `Invite`, `Meeting`, `Call` | `Create`, `Describe` (fills the form from one sentence), `PlanAgain` (a cancelled plan), `Join`, `Accept`, `Decline`, `Rsvp`, `Remind`, `Invite`, `CancelInvite`, `ContinueWithoutPending`, `Meeting`, `CancelMeeting` | The invited person answers; the manager does the rest |
| `Preferences` | `Index` (six steps), `Combine`, `Wish` | `Save` (a draft, or the final answers) | Each member, only their own |
| `Recommendations` | `Index`, `Fairness`, `Compromise` | `Find` (works once per room), `ContinueWithoutPending`, `StartVoting`, `WithoutGuide` and `WithGuide` (trips) | Manager |
| `Voting` | `Index`, `Lock` | `Cast`, `Revote`, `Restart`, `Lock` | Members vote; the manager does the rest |
| `FinalPlan` | `Index`, `Brief`, `Calendar` (file), `Reserve`, `Withdraw` | `Complete`, `Reserve`, `Withdraw` | Manager |
| `EventOffers` | `Index` (the brief and the organisers who answered) | `Ask` organisers, `Open` or `Close` a studio | The customer |
| `Studio` | `Index` | `Keep` (a private draft), `Send`, `Approve`, `TakeBack`, `Confirm`, `End`, `Message` | The customer and that organiser; only the customer confirms |
| `Messages` | `Index` | Reply | Both sides of the request |
| `Notifications` | The bell | Mark as read | The person themself |

## Member pages

| Controller | What it does |
|---|---|
| `Memories` | Archive and shared galleries: photos, captions, tags, likes, order, look, reports |
| `Profile` | Name, picture, settings, saved places, own photos |
| `Account` | `Login`, `Register`, `Verify`, `Forgot`, `Reset`, `Logout` |
| `Home`, `Pricing` | The public pages |
| `Providers` | The public details of a partner, a place or a guide, in a dialog |

## Partners

| Controller | What it does |
|---|---|
| `PartnerAccount` | The account inside the first step of the partner application: `Start`, `Verify`, `Resend`, `LogIn` |
| `Partners` | Landing page, `Choose`, `Apply`, `Status`, `Subscription`, public organisers |
| `Workspace` | The partner's own workspace: one page per tab (`Overview`, `Requests`, `Calendar`, the offer pages, `Insights`, the business pages), one form per change. It always works on the partner of the signed-in owner; no address carries a partner number |

## Admin (`/Admin/…`)

`Areas/Admin/Controllers`: Dashboard, Users, Rooms, Places, Partners (also their subscriptions), Reports, Statistics, Settings.
Every controller inherits `AdminControllerBase`, which lets only administrators in.
