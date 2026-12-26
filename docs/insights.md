# Insights: what each number means

The page is `/Workspace/Insights`. `InsightsService` reads the rows of one partner, `InsightMath` calculates without a database, and every number comes
from something that happened. Nothing is estimated.

## Rules

- **Fewer than five is not a percentage.** Below five the page shows "2 of 3". A comparison with the time before needs five requests in that time, and a partner who was already on Gather then.
- **Groups stay private.** A partner never sees votes, wishes or members' budgets. "Chose you" appears only when at least five groups had the partner in their options. With fewer, a partner could work out what one group decided.
- **Unknown is not zero.** Gather counts views since the first day in `partner_daily_stats`. Earlier days are marked "Not counted yet".
- **An agreed event price is a quotation.** Gather takes no payment, so no number is called income.

## The numbers

| Number | How it is counted |
|---|---|
| Groups that asked | different Gathers with a request sent in the period |
| Confirmed | requests that were ever confirmed, of all requests that are finished or confirmed |
| Until you answer | time from sending to the first step of the partner in `request_events`; the middle value, so one slow answer does not change it. Requests from before the history table are left out |
| From suggestion to booking | Gathers whose saved options include the partner → it is their locked plan → they sent a request → it was confirmed. Each step counts only Gathers of the step before |
| From request to event | the same for event organisers: asked → yes → studio opened → confirmed |
| When they want to come | the requested day and time; a visit before 5:00 belongs to the evening before |
| Views | one person counts once a day; the owner and administrators never count |
| Fullest moments (restaurant) | people of confirmed groups at the same time, against the seats the restaurant gives Gather **today** |
| Sessions (activity) | booked seats of sessions that were not cancelled; "added by you" are bookings written by hand |
| Places (guide) | the stops of the tours groups asked for |
| On the table (events) | items in the newest version of each studio, without the parts that are always included |

"Worth a look" shows at most three ideas. Each one names the number it comes from and links to the page where the partner can act.
