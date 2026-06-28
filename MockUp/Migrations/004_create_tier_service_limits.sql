-- Migration 004: Create tier_service_limits table
-- monthly_limit = 0 means no access, -1 means unlimited

CREATE TABLE IF NOT EXISTS tier_service_limits (
    tier_id         INT NOT NULL,
    service_id      INT NOT NULL,
    monthly_limit   INT NOT NULL,
    PRIMARY KEY (tier_id, service_id),
    CONSTRAINT fk_tier_service_limits_tier
        FOREIGN KEY (tier_id) REFERENCES subscription_tiers(tier_id)
        ON DELETE CASCADE,
    CONSTRAINT fk_tier_service_limits_service
        FOREIGN KEY (service_id) REFERENCES services(service_id)
        ON DELETE CASCADE
);

INSERT INTO tier_service_limits (tier_id, service_id, monthly_limit)
VALUES
    (1, 1, 2),
    (1, 2, 1),
    (1, 3, -1),
    (1, 4, -1),
    (1, 5, -1),
    (1, 6, -1),
    (1, 7, -1),
    (2, 1, 10),
    (2, 2, 5),
    (2, 3, -1),
    (2, 4, -1),
    (2, 5, -1),
    (2, 6, -1),
    (2, 7, -1),
    (3, 1, -1),
    (3, 2, -1),
    (3, 3, -1),
    (3, 4, -1),
    (3, 5, -1),
    (3, 6, -1),
    (3, 7, -1)
ON DUPLICATE KEY UPDATE
    monthly_limit = VALUES(monthly_limit);
