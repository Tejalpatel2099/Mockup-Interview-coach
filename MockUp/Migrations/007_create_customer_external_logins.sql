UPDATE customers
SET email = LOWER(TRIM(email));

SET @has_email_index = (
    SELECT COUNT(*)
    FROM information_schema.statistics
    WHERE table_schema = DATABASE()
      AND table_name = 'customers'
      AND index_name = 'uq_customers_email'
);

SET @add_email_index_sql = IF(
    @has_email_index = 0,
    'ALTER TABLE customers ADD UNIQUE KEY uq_customers_email (email)',
    'SELECT 1'
);

PREPARE add_email_index FROM @add_email_index_sql;
EXECUTE add_email_index;
DEALLOCATE PREPARE add_email_index;

CREATE TABLE IF NOT EXISTS customer_external_logins (
    customer_external_login_id INT NOT NULL AUTO_INCREMENT,
    customer_id INT NOT NULL,
    provider VARCHAR(50) NOT NULL,
    provider_key VARCHAR(255) NOT NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (customer_external_login_id),
    UNIQUE KEY uq_customer_external_logins_provider_key (provider, provider_key),
    KEY ix_customer_external_logins_customer_id (customer_id),
    CONSTRAINT fk_customer_external_logins_customer
        FOREIGN KEY (customer_id)
        REFERENCES customers(customer_id)
        ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
