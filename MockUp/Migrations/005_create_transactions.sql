-- Migration 005: Create transactions table
-- Transactions act as the ledger for services
-- Each row records one service usage event by a customer

CREATE TABLE IF NOT EXISTS transactions (
    transaction_id       INT             NOT NULL AUTO_INCREMENT,
    customer_id          INT             NOT NULL,
    service_id           INT             NOT NULL,
    interview_request_id INT             NULL,
    transaction_date     DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    quantity_used        INT             NOT NULL DEFAULT 1,
    value_at_time        DECIMAL(10, 2)  NOT NULL DEFAULT 0.00,
    tier_at_time         VARCHAR(50)     NOT NULL,

    PRIMARY KEY (transaction_id),

    KEY idx_transactions_customer (customer_id),
    KEY idx_transactions_service (service_id),
    KEY idx_transactions_date (transaction_date),
    KEY idx_transactions_interview_request (interview_request_id),

    CONSTRAINT fk_transactions_customer
        FOREIGN KEY (customer_id)
        REFERENCES customers(customer_id)
        ON DELETE RESTRICT,

    CONSTRAINT fk_transactions_service
        FOREIGN KEY (service_id)
        REFERENCES services(service_id)
        ON DELETE RESTRICT,

    CONSTRAINT fk_transactions_interview_request
        FOREIGN KEY (interview_request_id)
        REFERENCES interview_requests(interview_request_id)
        ON DELETE SET NULL
);
