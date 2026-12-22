/* Move the open demo plans forward by whole weeks, for a later presentation.

   Run it on a DEMO database only, with the demo stopped. It refuses any database without "Demo" in its name.
   Whole weeks keep every weekday, so opening hours and activity sessions still match the saved top 3.
   Completed rooms (the album) stay in the past. Nothing else changes: no names, answers, votes, scores or prices.

   1. Set @weeks. The first open plan must be later than the presentation day.
   2. Run the whole file. It prints the new dates.
   3. Make a new backup (backup-demo.ps1). */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @weeks int = 4;
DECLARE @days int = @weeks * 7;

IF DB_NAME() NOT LIKE '%Demo%'
    THROW 50001, 'This script only runs on a demo database.', 1;
IF @weeks NOT BETWEEN 1 AND 26
    THROW 50002, 'Choose 1 to 26 weeks.', 1;

BEGIN TRANSACTION;

DECLARE @open TABLE (id int PRIMARY KEY);
INSERT @open SELECT id FROM rooms WHERE stage <> 'done';

UPDATE rooms SET start_date = DATEADD(day, @days, start_date), end_date = DATEADD(day, @days, end_date),
    meeting_at = DATEADD(day, @days, meeting_at)
WHERE id IN (SELECT id FROM @open);

UPDATE slot SET available_on = DATEADD(day, @days, slot.available_on)
FROM preference_slots slot
JOIN preferences answer ON answer.id = slot.preference_id
JOIN room_members member ON member.id = answer.member_id
WHERE member.room_id IN (SELECT id FROM @open);

-- The saved top 3 keeps its scores and order; only the suggested and locked days move.
UPDATE recommendations SET planned_date = DATEADD(day, @days, planned_date),
    rule_scores = CASE WHEN JSON_VALUE(rule_scores, '$.SuggestedDate') IS NULL THEN rule_scores
        ELSE JSON_MODIFY(rule_scores, '$.SuggestedDate',
            CONVERT(varchar(10), DATEADD(day, @days, CONVERT(date, JSON_VALUE(rule_scores, '$.SuggestedDate'), 23)), 23)) END
WHERE room_id IN (SELECT id FROM @open);

UPDATE partner_requests SET requested_date = DATEADD(day, @days, requested_date), offer_date = DATEADD(day, @days, offer_date)
WHERE room_id IN (SELECT id FROM @open);

UPDATE activity_sessions SET session_date = DATEADD(day, @days, session_date);
UPDATE group_offers SET ends_on = DATEADD(day, @days, ends_on) WHERE ended_at IS NULL;
UPDATE partner_subscriptions SET ends_on = DATEADD(day, @days, ends_on) WHERE status = 'active';

COMMIT TRANSACTION;

SELECT id, name, stage, start_date, end_date FROM rooms ORDER BY id;
