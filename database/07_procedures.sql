-- ============================================================================
-- BANKWISE: Banking Operations and SQL Analytics System
-- Script 07: Stored Procedures
-- ============================================================================

USE bankwise_db;

DROP PROCEDURE IF EXISTS GetCustomerTransactionHistory;
DROP PROCEDURE IF EXISTS GetBranchAccountSummary;

DELIMITER $$

-- ----------------------------------------------------------------------------
-- Procedure 1: GetCustomerTransactionHistory
-- Returns chronological ledger entries across all accounts of a customer,
-- with optional inclusive start/end date filters.
-- ----------------------------------------------------------------------------
CREATE PROCEDURE GetCustomerTransactionHistory(
    IN p_customer_id INT,
    IN p_start_date  DATE,
    IN p_end_date    DATE
)
BEGIN
    SELECT
        t.transaction_id,
        t.reference_number,
        t.transaction_date,
        a.account_number,
        atp.type_name AS account_type,
        b.branch_name,
        tt.type_name AS transaction_type,
        t.amount,
        t.transaction_status,
        t.description
    FROM transactions t
    INNER JOIN accounts a
        ON t.account_id = a.account_id
    INNER JOIN account_types atp
        ON a.account_type_id = atp.account_type_id
    INNER JOIN branches b
        ON a.branch_id = b.branch_id
    INNER JOIN transaction_types tt
        ON t.transaction_type_id = tt.transaction_type_id
    WHERE a.customer_id = p_customer_id
      AND (p_start_date IS NULL OR DATE(t.transaction_date) >= p_start_date)
      AND (p_end_date   IS NULL OR DATE(t.transaction_date) <= p_end_date)
    ORDER BY t.transaction_date DESC, t.transaction_id DESC;
END$$

-- ----------------------------------------------------------------------------
-- Procedure 2: GetBranchAccountSummary
-- Summarizes account counts and deposit balances by branch and account type.
-- Pass NULL for p_branch_id to return all branches.
-- ----------------------------------------------------------------------------
CREATE PROCEDURE GetBranchAccountSummary(
    IN p_branch_id INT
)
BEGIN
    SELECT
        b.branch_id,
        b.branch_code,
        b.branch_name,
        b.city,
        atp.type_name AS account_type,
        COUNT(a.account_id) AS total_accounts,
        SUM(CASE WHEN a.account_status = 'ACTIVE' THEN 1 ELSE 0 END) AS active_accounts,
        COALESCE(SUM(a.current_balance), 0.00) AS total_balance,
        COALESCE(ROUND(AVG(a.current_balance), 2), 0.00) AS avg_balance
    FROM branches b
    LEFT JOIN accounts a
        ON b.branch_id = a.branch_id
    LEFT JOIN account_types atp
        ON a.account_type_id = atp.account_type_id
    WHERE p_branch_id IS NULL OR b.branch_id = p_branch_id
    GROUP BY
        b.branch_id,
        b.branch_code,
        b.branch_name,
        b.city,
        atp.type_name
    ORDER BY
        b.branch_name,
        total_balance DESC;
END$$

DELIMITER ;
