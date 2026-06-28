-- Migration 009: Support anonymized customer account deletion.
-- Deleted customers remain as tombstones so transaction history keeps its FK target.

ALTER TABLE customers
    ADD COLUMN is_deleted TINYINT(1) NOT NULL DEFAULT 0,
    ADD COLUMN deleted_at DATETIME NULL;

CREATE INDEX idx_customers_is_deleted ON customers (is_deleted);
