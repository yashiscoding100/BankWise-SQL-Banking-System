-- ============================================================================
-- BANKWISE: Banking Operations and SQL Analytics System
-- Script 05: 28 Business & Analytical SQL Queries (MySQL 8.0+)
-- Covers: Basic SQL, String/Date/Aggregate Functions, INNER/LEFT/RIGHT/Self JOIN,
--         GROUP BY / HAVING, Subqueries, CTEs, Window Functions, Views, EXPLAIN
-- ============================================================================

USE bankwise_db;

-- ============================================================================
-- SECTION 1: CUSTOMER ANALYTICS
-- ============================================================================

-- Q1 [Basic SQL + String/Date Functions]: Active customers by city directory
-- Business Question: List distinct customer cities and formatted customer details
--   for customers onboarded in 2026 whose email matches a domain or prefix.
SELECT DISTINCT
    c.customer_id,
    UPPER(CONCAT(c.last_name, ', ', c.first_name)) AS formatted_name,
    LOWER(c.email) AS email_normalized,
    c.city,
    DATE(c.created_at) AS onboarded_date
FROM customers c
WHERE c.customer_status = 'ACTIVE'
  AND c.city IN ('Mumbai', 'Delhi', 'Bengaluru', 'Hyderabad', 'Pune')
  AND YEAR(c.created_at) = 2026
  AND c.email LIKE '%@%'
ORDER BY c.city ASC, formatted_name ASC
LIMIT 25;

-- Q2 [LEFT JOIN + IS NULL]: Customers with zero transactions
-- Business Question: Which customers have never completed a transaction (no accounts
--   or dormant accounts with zero transactions) for onboarding outreach?
SELECT
    c.customer_id,
    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
    c.email,
    c.city,
    c.customer_status,
    COUNT(a.account_id) AS account_count
FROM customers c
LEFT JOIN accounts a
    ON c.customer_id = a.customer_id
LEFT JOIN transactions t
    ON a.account_id = t.account_id
WHERE t.transaction_id IS NULL
GROUP BY c.customer_id, c.first_name, c.last_name, c.email, c.city, c.customer_status
ORDER BY c.customer_id ASC;

-- Q3 [Subquery (NOT IN / NOT EXISTS)]: Customers who have never taken a loan
-- Business Question: Identify active high-potential customers with no loan history
--   for targeted personal/home loan cross-selling.
SELECT
    cas.customer_id,
    cas.customer_name,
    cas.city,
    cas.total_accounts,
    cas.total_balance
FROM customer_account_summary cas
WHERE cas.customer_status = 'ACTIVE'
  AND cas.customer_id NOT IN (
      SELECT DISTINCT l.customer_id
      FROM loans l
  )
ORDER BY cas.total_balance DESC
LIMIT 20;

-- Q4 [Scalar Subquery + View]: Customers with total balance above bank average
-- Business Question: Which customers hold a combined balance above the average
--   customer balance across the bank?
SELECT
    cas.customer_id,
    cas.customer_name,
    cas.city,
    cas.total_accounts,
    cas.total_balance,
    ROUND(
        cas.total_balance - (SELECT AVG(total_balance) FROM customer_account_summary),
        2
    ) AS variance_above_avg
FROM customer_account_summary cas
WHERE cas.total_balance > (
    SELECT AVG(total_balance)
    FROM customer_account_summary
)
ORDER BY cas.total_balance DESC
LIMIT 25;

-- Q5 [Window Functions: RANK, DENSE_RANK, ROW_NUMBER]: Customer wealth ranking
-- Business Question: Rank customers globally and within each city by total deposit balance.
SELECT
    cas.customer_id,
    cas.customer_name,
    cas.city,
    cas.total_balance,
    ROW_NUMBER() OVER (ORDER BY cas.total_balance DESC, cas.customer_id ASC) AS global_row_num,
    RANK() OVER (ORDER BY cas.total_balance DESC) AS global_rank,
    DENSE_RANK() OVER (PARTITION BY cas.city ORDER BY cas.total_balance DESC) AS city_rank
FROM customer_account_summary cas
WHERE cas.total_accounts > 0
ORDER BY cas.total_balance DESC
LIMIT 30;

-- Q6 [Self JOIN]: Co-city high-balance customer pairs in the same home branch
-- Business Question: Find pairs of distinct active customers in the same city
--   who share a home branch and both hold >= 100,000 in an account (relationship referral analysis).
SELECT
    a1.branch_id,
    b.branch_name,
    c1.city,
    CONCAT(c1.first_name, ' ', c1.last_name) AS customer_one,
    a1.current_balance AS balance_one,
    CONCAT(c2.first_name, ' ', c2.last_name) AS customer_two,
    a2.current_balance AS balance_two
FROM accounts a1
INNER JOIN accounts a2
    ON a1.branch_id = a2.branch_id
   AND a1.customer_id < a2.customer_id
INNER JOIN customers c1
    ON a1.customer_id = c1.customer_id
INNER JOIN customers c2
    ON a2.customer_id = c2.customer_id
   AND c1.city = c2.city
INNER JOIN branches b
    ON a1.branch_id = b.branch_id
WHERE a1.current_balance >= 100000.00
  AND a2.current_balance >= 100000.00
  AND a1.account_status = 'ACTIVE'
  AND a2.account_status = 'ACTIVE'
ORDER BY b.branch_name, (a1.current_balance + a2.current_balance) DESC
LIMIT 20;

-- ============================================================================
-- SECTION 2: ACCOUNT ANALYTICS
-- ============================================================================

-- Q7 [INNER JOIN + GROUP BY + Aggregate Functions]: Account distribution by product type
-- Business Question: How many accounts and total deposits exist per account type,
--   along with min, max, and average balance?
SELECT
    atp.type_name AS account_type,
    atp.minimum_balance,
    atp.interest_rate,
    COUNT(a.account_id) AS total_accounts,
    SUM(CASE WHEN a.account_status = 'ACTIVE' THEN 1 ELSE 0 END) AS active_accounts,
    COALESCE(SUM(a.current_balance), 0.00) AS total_balance,
    COALESCE(ROUND(AVG(a.current_balance), 2), 0.00) AS avg_balance,
    COALESCE(MIN(a.current_balance), 0.00) AS min_balance,
    COALESCE(MAX(a.current_balance), 0.00) AS max_balance
FROM account_types atp
LEFT JOIN accounts a
    ON atp.account_type_id = a.account_type_id
GROUP BY atp.account_type_id, atp.type_name, atp.minimum_balance, atp.interest_rate
ORDER BY total_balance DESC;

-- Q8 [RIGHT JOIN]: Account types coverage across active/frozen accounts
-- Business Question: Demonstrate RIGHT JOIN to audit all defined account types
--   against accounts opened in 2026.
SELECT
    atp.type_name AS account_type,
    COUNT(a.account_id) AS accounts_opened_2026,
    COALESCE(SUM(a.current_balance), 0.00) AS total_balance_2026
FROM accounts a
RIGHT JOIN account_types atp
    ON a.account_type_id = atp.account_type_id
   AND YEAR(a.opening_date) = 2026
GROUP BY atp.account_type_id, atp.type_name
ORDER BY accounts_opened_2026 DESC;

-- Q9 [GROUP BY + HAVING]: Customers holding multiple accounts with high aggregate balance
-- Business Question: Identify customers who own >= 2 accounts and maintain >= 50,000 total balance.
SELECT
    c.customer_id,
    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
    COUNT(a.account_id) AS account_count,
    SUM(a.current_balance) AS combined_balance,
    ROUND(AVG(a.current_balance), 2) AS avg_account_balance
FROM customers c
INNER JOIN accounts a
    ON c.customer_id = a.customer_id
GROUP BY c.customer_id, c.first_name, c.last_name
HAVING COUNT(a.account_id) >= 2
   AND SUM(a.current_balance) >= 50000.00
ORDER BY combined_balance DESC;

-- Q10 [Subquery + BETWEEN]: Accounts with single transactions exceeding threshold
-- Business Question: Find active accounts that recorded at least one transaction
--   between 75,000 and 500,000 in 2026.
SELECT
    a.account_id,
    a.account_number,
    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
    atp.type_name AS account_type,
    a.current_balance
FROM accounts a
INNER JOIN customers c
    ON a.customer_id = c.customer_id
INNER JOIN account_types atp
    ON a.account_type_id = atp.account_type_id
WHERE a.account_status = 'ACTIVE'
  AND a.account_id IN (
      SELECT DISTINCT t.account_id
      FROM transactions t
      WHERE t.transaction_status = 'COMPLETED'
        AND t.amount BETWEEN 75000.00 AND 500000.00
        AND YEAR(t.transaction_date) = 2026
  )
ORDER BY a.current_balance DESC
LIMIT 25;

-- Q11 [LEFT JOIN + Compliance Check]: Active accounts below minimum balance requirement
-- Business Question: Which active accounts currently violate their product's minimum balance?
SELECT
    a.account_number,
    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
    b.branch_name,
    atp.type_name AS account_type,
    atp.minimum_balance,
    a.current_balance,
    ROUND(atp.minimum_balance - a.current_balance, 2) AS shortfall
FROM accounts a
INNER JOIN customers c
    ON a.customer_id = c.customer_id
INNER JOIN branches b
    ON a.branch_id = b.branch_id
INNER JOIN account_types atp
    ON a.account_type_id = atp.account_type_id
WHERE a.account_status = 'ACTIVE'
  AND a.current_balance < atp.minimum_balance
ORDER BY shortfall DESC;

-- ============================================================================
-- SECTION 3: TRANSACTION ANALYTICS
-- ============================================================================

-- Q12 [Aggregate + Date Functions]: Monthly deposits vs withdrawals summary
-- Business Question: Compare monthly total deposits, withdrawals, transfers,
--   and net cash flow across 2026.
SELECT
    txn_year,
    txn_month,
    month_label,
    total_transactions,
    total_deposits,
    total_withdrawals,
    total_transfers_out,
    total_transfers_in,
    net_cash_flow,
    avg_transaction_amount
FROM monthly_transaction_summary
ORDER BY txn_year ASC, txn_month ASC;

-- Q13 [CTE + Subquery]: Accounts with higher-than-average transaction volume
-- Business Question: Which accounts generate significantly more transaction volume
--   than the bank-wide average account transaction count?
WITH account_txn_stats AS (
    SELECT
        a.account_id,
        a.account_number,
        CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
        COUNT(t.transaction_id) AS txn_count,
        COALESCE(SUM(t.amount), 0.00) AS total_volume
    FROM accounts a
    INNER JOIN customers c
        ON a.customer_id = c.customer_id
    INNER JOIN transactions t
        ON a.account_id = t.account_id
    WHERE t.transaction_status = 'COMPLETED'
    GROUP BY a.account_id, a.account_number, c.first_name, c.last_name
)
SELECT
    account_id,
    account_number,
    customer_name,
    txn_count,
    total_volume,
    ROUND((SELECT AVG(txn_count) FROM account_txn_stats), 2) AS avg_bank_txn_count
FROM account_txn_stats
WHERE txn_count > (SELECT AVG(txn_count) FROM account_txn_stats)
ORDER BY txn_count DESC, total_volume DESC
LIMIT 25;

-- Q14 [Window Function: LAG & LEAD]: Month-over-Month transaction volume & growth %
-- Business Question: Compare each month's total transaction volume against the
--   previous and next months using LAG() and LEAD().
WITH monthly_totals AS (
    SELECT
        month_label,
        total_transactions,
        (total_deposits + total_withdrawals + total_transfers_out + total_transfers_in) AS gross_volume
    FROM monthly_transaction_summary
)
SELECT
    month_label,
    total_transactions,
    gross_volume,
    LAG(gross_volume) OVER (ORDER BY month_label) AS prev_month_volume,
    LEAD(gross_volume) OVER (ORDER BY month_label) AS next_month_volume,
    ROUND(
        CASE
            WHEN LAG(gross_volume) OVER (ORDER BY month_label) IS NULL
              OR LAG(gross_volume) OVER (ORDER BY month_label) = 0 THEN NULL
            ELSE ((gross_volume - LAG(gross_volume) OVER (ORDER BY month_label))
                  / LAG(gross_volume) OVER (ORDER BY month_label)) * 100
        END,
        2
    ) AS mom_growth_pct
FROM monthly_totals
ORDER BY month_label ASC;

-- Q15 [Window Function: ROW_NUMBER() + PARTITION BY]: Largest transaction per customer
-- Business Question: What is the single largest completed transaction executed by each customer?
WITH ranked_customer_txns AS (
    SELECT
        c.customer_id,
        CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
        a.account_number,
        tt.type_name AS transaction_type,
        t.amount,
        t.transaction_date,
        t.reference_number,
        ROW_NUMBER() OVER (
            PARTITION BY c.customer_id
            ORDER BY t.amount DESC, t.transaction_date DESC
        ) AS rn
    FROM customers c
    INNER JOIN accounts a
        ON c.customer_id = a.customer_id
    INNER JOIN transactions t
        ON a.account_id = t.account_id
    INNER JOIN transaction_types tt
        ON t.transaction_type_id = tt.transaction_type_id
    WHERE t.transaction_status = 'COMPLETED'
)
SELECT
    customer_id,
    customer_name,
    account_number,
    transaction_type,
    amount AS largest_amount,
    transaction_date,
    reference_number
FROM ranked_customer_txns
WHERE rn = 1
ORDER BY largest_amount DESC
LIMIT 25;

-- Q16 [Window Function: SUM() OVER()]: Running cumulative transaction total per account
-- Business Question: Show chronological transactions with a running cash-flow balance
--   for top active accounts using SUM() OVER (PARTITION BY ... ORDER BY ...).
SELECT
    a.account_number,
    t.transaction_id,
    DATE(t.transaction_date) AS txn_date,
    tt.type_name AS transaction_type,
    CASE
        WHEN tt.type_name IN ('DEPOSIT', 'TRANSFER_IN') THEN t.amount
        ELSE -t.amount
    END AS signed_amount,
    SUM(
        CASE
            WHEN tt.type_name IN ('DEPOSIT', 'TRANSFER_IN') THEN t.amount
            ELSE -t.amount
        END
    ) OVER (
        PARTITION BY a.account_id
        ORDER BY t.transaction_date ASC, t.transaction_id ASC
    ) AS running_net_flow
FROM transactions t
INNER JOIN accounts a
    ON t.account_id = a.account_id
INNER JOIN transaction_types tt
    ON t.transaction_type_id = tt.transaction_type_id
WHERE t.transaction_status = 'COMPLETED'
  AND a.account_id <= 10
ORDER BY a.account_number, t.transaction_date ASC, t.transaction_id ASC
LIMIT 50;

-- Q17 [CTE: Customer Transaction Analysis]: Credit vs Debit behavior per customer
-- Business Question: Summarize each customer's inflow, outflow, and net transaction activity.
WITH customer_flows AS (
    SELECT
        c.customer_id,
        CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
        COUNT(t.transaction_id) AS txn_count,
        SUM(CASE WHEN tt.type_name IN ('DEPOSIT', 'TRANSFER_IN') THEN t.amount ELSE 0.00 END) AS total_inflow,
        SUM(CASE WHEN tt.type_name IN ('WITHDRAWAL', 'TRANSFER_OUT') THEN t.amount ELSE 0.00 END) AS total_outflow
    FROM customers c
    INNER JOIN accounts a
        ON c.customer_id = a.customer_id
    INNER JOIN transactions t
        ON a.account_id = t.account_id
    INNER JOIN transaction_types tt
        ON t.transaction_type_id = tt.transaction_type_id
    WHERE t.transaction_status = 'COMPLETED'
    GROUP BY c.customer_id, c.first_name, c.last_name
)
SELECT
    customer_id,
    customer_name,
    txn_count,
    total_inflow,
    total_outflow,
    ROUND(total_inflow - total_outflow, 2) AS net_flow
FROM customer_flows
ORDER BY (total_inflow + total_outflow) DESC
LIMIT 25;

-- Q18 [GROUP BY + HAVING]: Transaction status breakdown by type
-- Business Question: Analyze transaction success vs failure/reversal rates by type.
SELECT
    tt.type_name AS transaction_type,
    t.transaction_status,
    COUNT(*) AS txn_count,
    SUM(t.amount) AS total_amount,
    ROUND(AVG(t.amount), 2) AS avg_amount
FROM transactions t
INNER JOIN transaction_types tt
    ON t.transaction_type_id = tt.transaction_type_id
GROUP BY tt.type_name, t.transaction_status
HAVING COUNT(*) >= 1
ORDER BY tt.type_name, txn_count DESC;

-- ============================================================================
-- SECTION 4: LOAN ANALYTICS
-- ============================================================================

-- Q19 [Aggregate + GROUP BY]: Loan portfolio totals by loan category
-- Business Question: What is the total sanctioned principal, average interest rate,
--   and outstanding balance across each loan type?
SELECT
    los.loan_type,
    COUNT(los.loan_id) AS loan_count,
    SUM(los.principal_amount) AS total_principal,
    ROUND(AVG(los.interest_rate), 2) AS avg_interest_rate,
    SUM(los.total_payable) AS total_payable,
    SUM(los.total_paid) AS total_repaid,
    SUM(los.outstanding_balance) AS total_outstanding
FROM loan_outstanding_summary los
GROUP BY los.loan_type
ORDER BY total_principal DESC;

-- Q20 [View + Filter]: Top active/defaulted loans with highest outstanding balance
-- Business Question: Which active or defaulted loans carry the largest remaining debt?
SELECT
    loan_id,
    customer_name,
    branch_name,
    loan_type,
    principal_amount,
    total_payable,
    total_paid,
    outstanding_balance,
    loan_status
FROM loan_outstanding_summary
WHERE loan_status IN ('ACTIVE', 'DEFAULTED')
  AND outstanding_balance > 0
ORDER BY outstanding_balance DESC
LIMIT 20;

-- Q21 [CTE + Window Function]: Repayment completion ratio per active loan
-- Business Question: Calculate repayment progress percentage for each active loan
--   and rank borrowers by highest repayment progress.
WITH repayment_progress AS (
    SELECT
        loan_id,
        customer_name,
        loan_type,
        total_payable,
        total_paid,
        outstanding_balance,
        ROUND((total_paid / NULLIF(total_payable, 0)) * 100, 2) AS repaid_pct
    FROM loan_outstanding_summary
    WHERE loan_status = 'ACTIVE'
)
SELECT
    loan_id,
    customer_name,
    loan_type,
    total_payable,
    total_paid,
    outstanding_balance,
    COALESCE(repaid_pct, 0.00) AS repaid_pct,
    DENSE_RANK() OVER (ORDER BY repaid_pct DESC) AS repayment_rank
FROM repayment_progress
ORDER BY repaid_pct DESC, outstanding_balance ASC
LIMIT 25;

-- ============================================================================
-- SECTION 5: BRANCH PERFORMANCE
-- ============================================================================

-- Q22 [Multi-table JOIN + Aggregation]: Comprehensive branch scorecard
-- Business Question: Compare all 5 branches on total customers, accounts,
--   deposit balances, loan book size, and transaction counts.
WITH branch_accounts AS (
    SELECT
        branch_id,
        COUNT(DISTINCT customer_id) AS unique_customers,
        COUNT(account_id) AS total_accounts,
        COALESCE(SUM(current_balance), 0.00) AS total_deposits
    FROM accounts
    GROUP BY branch_id
),
branch_loans AS (
    SELECT
        branch_id,
        COUNT(loan_id) AS total_loans,
        COALESCE(SUM(principal_amount), 0.00) AS total_loan_principal
    FROM loans
    GROUP BY branch_id
),
branch_txns AS (
    SELECT
        a.branch_id,
        COUNT(t.transaction_id) AS total_transactions,
        COALESCE(SUM(t.amount), 0.00) AS total_txn_volume
    FROM accounts a
    INNER JOIN transactions t
        ON a.account_id = t.account_id
    WHERE t.transaction_status = 'COMPLETED'
    GROUP BY a.branch_id
)
SELECT
    b.branch_id,
    b.branch_code,
    b.branch_name,
    b.city,
    COALESCE(ba.unique_customers, 0) AS unique_customers,
    COALESCE(ba.total_accounts, 0) AS total_accounts,
    COALESCE(ba.total_deposits, 0.00) AS total_deposits,
    COALESCE(bl.total_loans, 0) AS total_loans,
    COALESCE(bl.total_loan_principal, 0.00) AS total_loan_principal,
    COALESCE(bt.total_transactions, 0) AS total_transactions,
    COALESCE(bt.total_txn_volume, 0.00) AS total_txn_volume
FROM branches b
LEFT JOIN branch_accounts ba ON b.branch_id = ba.branch_id
LEFT JOIN branch_loans bl ON b.branch_id = bl.branch_id
LEFT JOIN branch_txns bt ON b.branch_id = bt.branch_id
ORDER BY total_deposits DESC;

-- Q23 [Window Function: SUM() OVER()]: Branch deposit market share %
-- Business Question: What percentage of the bank's total deposits does each branch hold?
SELECT
    b.branch_code,
    b.branch_name,
    COUNT(a.account_id) AS account_count,
    COALESCE(SUM(a.current_balance), 0.00) AS branch_deposits,
    ROUND(
        COALESCE(SUM(a.current_balance), 0.00) * 100.0
        / NULLIF(SUM(COALESCE(SUM(a.current_balance), 0.00)) OVER (), 0),
        2
    ) AS deposit_share_pct
FROM branches b
LEFT JOIN accounts a
    ON b.branch_id = a.branch_id
GROUP BY b.branch_id, b.branch_code, b.branch_name
ORDER BY branch_deposits DESC;

-- ============================================================================
-- SECTION 6: SUSPICIOUS ACTIVITY DETECTION & QUERY OPTIMIZATION
-- ============================================================================

-- Q24 [Rule Detection Query 1]: High-value transactions (>= 100,000)
-- Business Question: Detect completed transactions >= 100,000 that are not yet
--   logged in suspicious_activities (simulated monitoring rule).
SELECT
    t.transaction_id,
    a.customer_id,
    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
    a.account_number,
    tt.type_name AS transaction_type,
    t.amount,
    t.transaction_date,
    'High-value transaction >= 100,000' AS rule_triggered,
    CASE
        WHEN t.amount >= 250000.00 THEN 'HIGH'
        ELSE 'MEDIUM'
    END AS suggested_risk_level
FROM transactions t
INNER JOIN accounts a ON t.account_id = a.account_id
INNER JOIN customers c ON a.customer_id = c.customer_id
INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
LEFT JOIN suspicious_activities sa
    ON t.transaction_id = sa.transaction_id
   AND sa.alert_reason = 'High-value transaction >= 100,000'
WHERE t.transaction_status = 'COMPLETED'
  AND t.amount >= 100000.00
  AND sa.alert_id IS NULL
ORDER BY t.amount DESC;

-- Q25 [Rule Detection Query 2 — Window Function Self-Comparison]: Rapid burst transactions
-- Business Question: Detect multiple transactions on the same account within 15 minutes
--   using TIMESTAMPDIFF + LAG() over (PARTITION BY account_id ORDER BY transaction_date).
WITH txn_gaps AS (
    SELECT
        t.transaction_id,
        t.account_id,
        a.customer_id,
        a.account_number,
        t.amount,
        t.transaction_date,
        LAG(t.transaction_date) OVER (
            PARTITION BY t.account_id
            ORDER BY t.transaction_date ASC, t.transaction_id ASC
        ) AS prev_txn_date
    FROM transactions t
    INNER JOIN accounts a ON t.account_id = a.account_id
    WHERE t.transaction_status = 'COMPLETED'
)
SELECT
    transaction_id,
    customer_id,
    account_number,
    amount,
    prev_txn_date,
    transaction_date,
    TIMESTAMPDIFF(MINUTE, prev_txn_date, transaction_date) AS minutes_since_prev
FROM txn_gaps
WHERE prev_txn_date IS NOT NULL
  AND TIMESTAMPDIFF(MINUTE, prev_txn_date, transaction_date) <= 15
ORDER BY transaction_date DESC;

-- Q26 [Rule Detection Query 3]: Unusually frequent withdrawals (>= 3 in a single day)
-- Business Question: Identify accounts executing 3 or more withdrawals on the same calendar day.
SELECT
    a.account_id,
    a.account_number,
    a.customer_id,
    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
    DATE(t.transaction_date) AS withdrawal_day,
    COUNT(*) AS withdrawal_count,
    SUM(t.amount) AS total_withdrawn
FROM transactions t
INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
INNER JOIN accounts a ON t.account_id = a.account_id
INNER JOIN customers c ON a.customer_id = c.customer_id
WHERE tt.type_name = 'WITHDRAWAL'
  AND t.transaction_status = 'COMPLETED'
GROUP BY a.account_id, a.account_number, a.customer_id, c.first_name, c.last_name, DATE(t.transaction_date)
HAVING COUNT(*) >= 3
ORDER BY withdrawal_count DESC, total_withdrawn DESC;

-- Q27 [Summary Report]: Suspicious activity alerts summary by risk level & status
-- Business Question: Summarize simulated monitoring alerts across risk levels and review states.
SELECT
    risk_level,
    investigation_status,
    COUNT(*) AS alert_count,
    MIN(alert_date) AS earliest_alert,
    MAX(alert_date) AS latest_alert
FROM suspicious_activities
GROUP BY risk_level, investigation_status
ORDER BY
    FIELD(risk_level, 'HIGH', 'MEDIUM', 'LOW'),
    FIELD(investigation_status, 'OPEN', 'UNDER_REVIEW', 'RESOLVED', 'DISMISSED');

-- Q28 [Query Optimization — EXPLAIN & EXPLAIN ANALYZE]:
-- Business Question: Verify that account statement and customer email lookups
--   use our secondary/unique indexes rather than full table scans.
EXPLAIN
SELECT transaction_id, amount, transaction_date, reference_number
FROM transactions
WHERE account_id = 1
  AND transaction_date >= '2026-06-01 00:00:00'
ORDER BY transaction_date DESC;

EXPLAIN ANALYZE
SELECT customer_id, first_name, last_name, customer_status
FROM customers
WHERE email = 'ayaan.agarwal1@example.com';
