-- Migration 008: Store Practice Answer Feedback limits only in tier_service_limits.

INSERT INTO services (service_id, name, description, category, value, is_premium_only, is_available)
VALUES (8, 'Practice Answer Feedback',
        'AI-scored feedback on your practice answers: STAR structure, clarity, and improvement tips',
        'Feedback', 4.99, 0, 1)
ON DUPLICATE KEY UPDATE
    name            = VALUES(name),
    description     = VALUES(description),
    category        = VALUES(category),
    value           = VALUES(value),
    is_premium_only = VALUES(is_premium_only);

INSERT INTO tier_service_limits (tier_id, service_id, monthly_limit)
VALUES
    (1, 8, 2),
    (2, 8, 5),
    (3, 8, -1)
ON DUPLICATE KEY UPDATE
    monthly_limit = VALUES(monthly_limit);

SET @has_max_practice_feedback = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'subscription_tiers'
      AND column_name = 'max_practice_feedback'
);

SET @drop_max_practice_feedback_sql = IF(
    @has_max_practice_feedback = 1,
    'ALTER TABLE subscription_tiers DROP COLUMN max_practice_feedback',
    'SELECT 1'
);

PREPARE drop_max_practice_feedback FROM @drop_max_practice_feedback_sql;
EXECUTE drop_max_practice_feedback;
DEALLOCATE PREPARE drop_max_practice_feedback;
