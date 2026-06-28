-- Migration 006: Add Practice Answer Feedback service and per-tier monthly cap
-- Run against the `mockup` database after migrations 001-005.

-- Add the monthly cap column directly on the tier row for fast single-row lookups
ALTER TABLE subscription_tiers
    ADD COLUMN max_practice_feedback INT NOT NULL DEFAULT 0;

-- Freemium: 2/month, Limited: 5/month, Premium: unlimited (-1)
UPDATE subscription_tiers SET max_practice_feedback = 2  WHERE tier_id = 1;
UPDATE subscription_tiers SET max_practice_feedback = 5  WHERE tier_id = 2;
UPDATE subscription_tiers SET max_practice_feedback = -1 WHERE tier_id = 3;

-- Seed the new service (service_id 8)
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
-- is_available excluded so a manually deactivated service is not restored on re-run

-- Wire service 7 into the tier-service limits table so the existing availability
-- system (CustomerServiceUsageService) picks it up automatically
INSERT INTO tier_service_limits (tier_id, service_id, monthly_limit)
VALUES
    (1, 8, 2),    -- Freemium
    (2, 8, 5),    -- Limited
    (3, 8, -1)    -- Premium (unlimited)
ON DUPLICATE KEY UPDATE
    monthly_limit = VALUES(monthly_limit);
