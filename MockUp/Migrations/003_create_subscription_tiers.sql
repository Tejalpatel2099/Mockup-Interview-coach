-- Migration 003: Create subscription_tiers table
-- Subscription tiers are pre-populated and ordered by tier_rank.

CREATE TABLE IF NOT EXISTS subscription_tiers (
    tier_id         INT             NOT NULL,
    tier_name       VARCHAR(50)     NOT NULL,
    description     TEXT            NOT NULL,
    monthly_price   DECIMAL(10, 2)  NOT NULL DEFAULT 0.00,
    is_popular      TINYINT(1)      NOT NULL DEFAULT 0,
    is_preselected  TINYINT(1)      NOT NULL DEFAULT 0,
    feedback_level  VARCHAR(50)     NOT NULL,
    tier_rank       INT             NOT NULL,
    PRIMARY KEY (tier_id),
    UNIQUE KEY uq_subscription_tiers_name (tier_name),
    UNIQUE KEY uq_subscription_tiers_rank (tier_rank)
);

INSERT INTO subscription_tiers
    (tier_id, tier_name, description, monthly_price, is_popular, is_preselected, feedback_level, tier_rank)
VALUES
    (1, 'Free', 'A simple way to get started with confidence', 0.00, 0, 0, 'Basic', 1),
    (2, 'Limited', 'The go-to plan for steady progress', 9.99, 1, 1, 'Standard', 2),
    (3, 'Premium', 'Unlimited practice plus the deepest feedback', 19.99, 0, 0, 'Detailed', 3)
ON DUPLICATE KEY UPDATE
    tier_name      = VALUES(tier_name),
    description    = VALUES(description),
    monthly_price  = VALUES(monthly_price),
    is_popular     = VALUES(is_popular),
    is_preselected = VALUES(is_preselected),
    feedback_level = VALUES(feedback_level),
    tier_rank      = VALUES(tier_rank);
