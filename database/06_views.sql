-- ============================================================================
-- BANKWISE: Banking Operations and SQL Analytics System
-- Script 06: Analytical Views
-- ============================================================================

USE bankwise_db;

-- ----------------------------------------------------------------------------
-- View 1: customer_account_summary
-- Summarizes each customer's account footprint and aggregate balances.
-- Uses LEFT JOIN + COALESCE so customers without accounts are still visible.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW customer_account_summary AS
SELECT
    c.customer_id,
    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
    c.email,
    c.city,
    c.customer_status,
    COUNT(a.account_id) AS total_accounts,
    SUM(CASE WHEN a.account_status = 'ACTIVE' THEN 1 ELSE 0 END) AS active_accounts,
    COALESCE(SUM(a.current_balance), 0.00) AS total_balance,
    COALESCE(ROUND(AVG(a.current_balance), 2), 0.00) AS avg_balance,
    MAX(a.opening_date) AS latest_account_opened
FROM customers c
LEFT JOIN accounts a
    ON c.customer_id = a.customer_id
GROUP BY
    c.customer_id,
    c.first_name,
    c.last_name,
    c.email,
    c.city,
    c.customer_status;

-- ----------------------------------------------------------------------------
-- View 2: monthly_transaction_summary
-- Aggregates completed transaction volume and cash flows by year and month.
-- Powers dashboard charts and MoM window-function comparisons.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW monthly_transaction_summary AS
SELECT
    YEAR(t.transaction_date) AS txn_year,
    MONTH(t.transaction_date) AS txn_month,
    DATE_FORMAT(t.transaction_date, '%Y-%m') AS month_label,
    COUNT(*) AS total_transactions,
    COALESCE(SUM(CASE WHEN tt.type_name = 'DEPOSIT' THEN t.amount ELSE 0.00 END), 0.00) AS total_deposits,
    COALESCE(SUM(CASE WHEN tt.type_name = 'WITHDRAWAL' THEN t.amount ELSE 0.00 END), 0.00) AS total_withdrawals,
    COALESCE(SUM(CASE WHEN tt.type_name = 'TRANSFER_OUT' THEN t.amount ELSE 0.00 END), 0.00) AS total_transfers_out,
    COALESCE(SUM(CASE WHEN tt.type_name = 'TRANSFER_IN' THEN t.amount ELSE 0.00 END), 0.00) AS total_transfers_in,
    COALESCE(SUM(
        CASE
            WHEN tt.type_name IN ('DEPOSIT', 'TRANSFER_IN') THEN t.amount
            WHEN tt.type_name IN ('WITHDRAWAL', 'TRANSFER_OUT') THEN -t.amount
            ELSE 0.00
        END
    ), 0.00) AS net_cash_flow,
    ROUND(AVG(t.amount), 2) AS avg_transaction_amount
FROM transactions t
INNER JOIN transaction_types tt
    ON t.transaction_type_id = tt.transaction_type_id
WHERE t.transaction_status = 'COMPLETED'
GROUP BY
    YEAR(t.transaction_date),
    MONTH(t.transaction_date),
    DATE_FORMAT(t.transaction_date, '%Y-%m');

-- ----------------------------------------------------------------------------
-- View 3: loan_outstanding_summary
-- Derives total payable (principal + annualized simple interest) and remaining
-- outstanding balance per loan using completed repayments in loan_payments.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW loan_outstanding_summary AS
SELECT
    l.loan_id,
    l.customer_id,
    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
    l.branch_id,
    b.branch_name,
    l.loan_type,
    l.principal_amount,
    l.interest_rate,
    l.tenure_months,
    l.loan_start_date,
    l.loan_status,
    ROUND(l.principal_amount * (1 + (l.interest_rate / 100.0) * (l.tenure_months / 12.0)), 2) AS total_payable,
    COALESCE(SUM(CASE WHEN lp.payment_status = 'COMPLETED' THEN lp.payment_amount ELSE 0.00 END), 0.00) AS total_paid,
    GREATEST(
        0.00,
        ROUND(
            l.principal_amount * (1 + (l.interest_rate / 100.0) * (l.tenure_months / 12.0))
            - COALESCE(SUM(CASE WHEN lp.payment_status = 'COMPLETED' THEN lp.payment_amount ELSE 0.00 END), 0.00),
            2
        )
    ) AS outstanding_balance,
    COUNT(CASE WHEN lp.payment_status = 'COMPLETED' THEN 1 END) AS completed_payments
FROM loans l
INNER JOIN customers c
    ON l.customer_id = c.customer_id
INNER JOIN branches b
    ON l.branch_id = b.branch_id
LEFT JOIN loan_payments lp
    ON l.loan_id = lp.loan_id
GROUP BY
    l.loan_id,
    l.customer_id,
    c.first_name,
    c.last_name,
    l.branch_id,
    b.branch_name,
    l.loan_type,
    l.principal_amount,
    l.interest_rate,
    l.tenure_months,
    l.loan_start_date,
    l.loan_status;
