-- ============================================================================
-- BANKWISE: Banking Operations and SQL Analytics System
-- Script 03: Unique Constraints, Foreign Keys, and Performance Indexes
-- ============================================================================

USE bankwise_db;

-- ----------------------------------------------------------------------------
-- UNIQUE CONSTRAINTS (also create backing B-Tree indexes automatically)
-- ----------------------------------------------------------------------------
ALTER TABLE branches
    ADD CONSTRAINT uq_branches_code UNIQUE (branch_code);

ALTER TABLE account_types
    ADD CONSTRAINT uq_account_types_name UNIQUE (type_name);

ALTER TABLE customers
    ADD CONSTRAINT uq_customers_email UNIQUE (email),
    ADD CONSTRAINT uq_customers_phone UNIQUE (phone);

ALTER TABLE accounts
    ADD CONSTRAINT uq_accounts_number UNIQUE (account_number);

ALTER TABLE transaction_types
    ADD CONSTRAINT uq_transaction_types_name UNIQUE (type_name);

ALTER TABLE transactions
    ADD CONSTRAINT uq_transactions_reference UNIQUE (reference_number);

ALTER TABLE beneficiaries
    ADD CONSTRAINT uq_beneficiaries_customer_acct UNIQUE (customer_id, beneficiary_account_number);

ALTER TABLE suspicious_activities
    ADD CONSTRAINT uq_suspicious_txn_reason UNIQUE (transaction_id, alert_reason);

ALTER TABLE employees
    ADD CONSTRAINT uq_employees_username UNIQUE (username),
    ADD CONSTRAINT uq_employees_email UNIQUE (email);

-- ----------------------------------------------------------------------------
-- FOREIGN KEY CONSTRAINTS (Referential Integrity)
-- RESTRICT prevents accidental deletion of financial/audit history.
-- ----------------------------------------------------------------------------
ALTER TABLE accounts
    ADD CONSTRAINT fk_accounts_customer
        FOREIGN KEY (customer_id) REFERENCES customers(customer_id)
        ON UPDATE CASCADE ON DELETE RESTRICT,
    ADD CONSTRAINT fk_accounts_branch
        FOREIGN KEY (branch_id) REFERENCES branches(branch_id)
        ON UPDATE CASCADE ON DELETE RESTRICT,
    ADD CONSTRAINT fk_accounts_type
        FOREIGN KEY (account_type_id) REFERENCES account_types(account_type_id)
        ON UPDATE CASCADE ON DELETE RESTRICT;

ALTER TABLE transactions
    ADD CONSTRAINT fk_transactions_account
        FOREIGN KEY (account_id) REFERENCES accounts(account_id)
        ON UPDATE CASCADE ON DELETE RESTRICT,
    ADD CONSTRAINT fk_transactions_type
        FOREIGN KEY (transaction_type_id) REFERENCES transaction_types(transaction_type_id)
        ON UPDATE CASCADE ON DELETE RESTRICT;

ALTER TABLE beneficiaries
    ADD CONSTRAINT fk_beneficiaries_customer
        FOREIGN KEY (customer_id) REFERENCES customers(customer_id)
        ON UPDATE CASCADE ON DELETE CASCADE;

ALTER TABLE loans
    ADD CONSTRAINT fk_loans_customer
        FOREIGN KEY (customer_id) REFERENCES customers(customer_id)
        ON UPDATE CASCADE ON DELETE RESTRICT,
    ADD CONSTRAINT fk_loans_branch
        FOREIGN KEY (branch_id) REFERENCES branches(branch_id)
        ON UPDATE CASCADE ON DELETE RESTRICT;

ALTER TABLE loan_payments
    ADD CONSTRAINT fk_loan_payments_loan
        FOREIGN KEY (loan_id) REFERENCES loans(loan_id)
        ON UPDATE CASCADE ON DELETE RESTRICT;

ALTER TABLE suspicious_activities
    ADD CONSTRAINT fk_suspicious_transaction
        FOREIGN KEY (transaction_id) REFERENCES transactions(transaction_id)
        ON UPDATE CASCADE ON DELETE RESTRICT,
    ADD CONSTRAINT fk_suspicious_customer
        FOREIGN KEY (customer_id) REFERENCES customers(customer_id)
        ON UPDATE CASCADE ON DELETE RESTRICT;

ALTER TABLE employees
    ADD CONSTRAINT fk_employees_branch
        FOREIGN KEY (branch_id) REFERENCES branches(branch_id)
        ON UPDATE CASCADE ON DELETE SET NULL;

-- ----------------------------------------------------------------------------
-- SECONDARY PERFORMANCE INDEXES (with rationale)
-- Note: Unique indexes already cover customers(email), accounts(account_number),
--       transactions(reference_number), branches(branch_code), and employees(username).
-- ----------------------------------------------------------------------------

-- Supports customer directory sorting and prefix searches by last_name, first_name
CREATE INDEX idx_customers_name_status
    ON customers (last_name, first_name, customer_status);

-- Supports city-based demographic analytics and branch market segmentation
CREATE INDEX idx_customers_city
    ON customers (city);

-- Supports retrieving all active accounts for a customer without full table scan
CREATE INDEX idx_accounts_customer_status
    ON accounts (customer_id, account_status);

-- Supports branch-level account rollups and account-type distribution charts
CREATE INDEX idx_accounts_branch_type
    ON accounts (branch_id, account_type_id);

-- Composite index for account statement queries (WHERE account_id = ? ORDER BY transaction_date DESC)
-- and burst-detection window queries over (account_id, transaction_date)
CREATE INDEX idx_transactions_account_date
    ON transactions (account_id, transaction_date);

-- Supports date-range analytics, monthly volume charts, and dashboard period filters
CREATE INDEX idx_transactions_date_status
    ON transactions (transaction_date, transaction_status);

-- Supports loan portfolio queries filtered by customer and loan status
CREATE INDEX idx_loans_customer_status
    ON loans (customer_id, loan_status);

-- Supports branch loan performance and category breakdown analytics
CREATE INDEX idx_loans_branch_type
    ON loans (branch_id, loan_type);

-- Supports aggregating completed repayments per loan in loan_outstanding_summary
CREATE INDEX idx_loan_payments_loan_status
    ON loan_payments (loan_id, payment_status);

-- Supports dashboard pending alert counts and analyst triage sorted by risk & date
CREATE INDEX idx_suspicious_status_risk_date
    ON suspicious_activities (investigation_status, risk_level, alert_date);
