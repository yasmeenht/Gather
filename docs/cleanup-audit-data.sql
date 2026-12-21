-- D8 preserves audit history. This inventory intentionally contains no destructive statements.
-- IDs identify review candidates only and do not prove that a record belongs to a test.
SELECT COUNT(*) AS audit_users FROM users WHERE email LIKE 'audit1212.%@gather.test';
SELECT COUNT(*) AS candidate_rooms FROM rooms WHERE id IN (17, 18, 19);
SELECT COUNT(*) AS candidate_applications FROM partner_applications WHERE id BETWEEN 34 AND 37;
