using System.Data;
using System.Diagnostics;
using Bankwise.Api.Data;
using Bankwise.Api.DTOs;
using Bankwise.Api.Services;
using Dapper;
using MySqlConnector;

namespace Bankwise.Api.Repositories;

/// <summary>
/// Executes curated, read-only analytical SQL queries across all 6 BANKWISE analytics sections
/// and returns column schemas, live MySQL results, and execution latency.
/// </summary>
public sealed class AnalyticsRepository
{
    private readonly MySqlConnectionFactory _db;

    public AnalyticsRepository(MySqlConnectionFactory db) => _db = db;

    private static readonly IReadOnlyList<AnalyticsQueryDefinitionDto> Catalog =
    [
        // --- 1. Customer Analytics ---
        new()
        {
            Key = "cust-city-directory",
            Section = "Customer Analytics",
            Title = "Q1. Active Metropolitan Customer Directory",
            BusinessQuestion = "Which active customers in major metro cities onboarded in 2026?",
            SqlConcept = "SELECT DISTINCT, IN, LIKE, UPPER, LOWER, CONCAT, DATE, YEAR, ORDER BY, LIMIT",
            Description = "Demonstrates basic filtering, string formatting, and date functions.",
            Sql = """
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
                """
        },
        new()
        {
            Key = "cust-zero-txns",
            Section = "Customer Analytics",
            Title = "Q2. Customers With Zero Transactions",
            BusinessQuestion = "Which customers have never completed a transaction (dormant or no account)?",
            SqlConcept = "LEFT JOIN + IS NULL + GROUP BY",
            Description = "Identifies unengaged customers using LEFT JOIN anti-join filtering.",
            Sql = """
                SELECT
                    c.customer_id,
                    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                    c.email,
                    c.city,
                    c.customer_status,
                    COUNT(a.account_id) AS account_count
                FROM customers c
                LEFT JOIN accounts a ON c.customer_id = a.customer_id
                LEFT JOIN transactions t ON a.account_id = t.account_id
                WHERE t.transaction_id IS NULL
                GROUP BY c.customer_id, c.first_name, c.last_name, c.email, c.city, c.customer_status
                ORDER BY c.customer_id ASC;
                """
        },
        new()
        {
            Key = "cust-no-loans",
            Section = "Customer Analytics",
            Title = "Q3. Loan Cross-Sell Prospects (Never Borrowed)",
            BusinessQuestion = "Which active customers hold healthy balances and have never taken a loan?",
            SqlConcept = "View (customer_account_summary) + NOT IN Subquery",
            Description = "Combines an aggregate SQL view with a subquery to find loan cross-sell leads.",
            Sql = """
                SELECT
                    cas.customer_id,
                    cas.customer_name,
                    cas.city,
                    cas.total_accounts,
                    cas.total_balance
                FROM customer_account_summary cas
                WHERE cas.customer_status = 'ACTIVE'
                  AND cas.customer_id NOT IN (SELECT DISTINCT l.customer_id FROM loans l)
                ORDER BY cas.total_balance DESC
                LIMIT 20;
                """
        },
        new()
        {
            Key = "cust-above-avg-balance",
            Section = "Customer Analytics",
            Title = "Q4. Customers Above Bank Average Balance",
            BusinessQuestion = "Which customers hold a total deposit balance higher than the bank-wide average?",
            SqlConcept = "Scalar Subquery + View + ROUND()",
            Description = "Compares individual customer total balances against the global mean.",
            Sql = """
                SELECT
                    cas.customer_id,
                    cas.customer_name,
                    cas.city,
                    cas.total_accounts,
                    cas.total_balance,
                    ROUND(cas.total_balance - (SELECT AVG(total_balance) FROM customer_account_summary), 2) AS variance_above_avg
                FROM customer_account_summary cas
                WHERE cas.total_balance > (SELECT AVG(total_balance) FROM customer_account_summary)
                ORDER BY cas.total_balance DESC
                LIMIT 25;
                """
        },
        new()
        {
            Key = "cust-wealth-ranking",
            Section = "Customer Analytics",
            Title = "Q5. Global & City-Wise Wealth Ranking",
            BusinessQuestion = "How do customers rank globally and within their city by total deposit balance?",
            SqlConcept = "Window Functions: ROW_NUMBER(), RANK(), DENSE_RANK() OVER (PARTITION BY)",
            Description = "Contrasts non-tying ROW_NUMBER, gapped RANK, and dense city rankings.",
            Sql = """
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
                LIMIT 25;
                """
        },
        new()
        {
            Key = "cust-self-join-peers",
            Section = "Customer Analytics",
            Title = "Q6. Same-Branch Co-City High-Balance Pairs",
            BusinessQuestion = "Which pairs of active customers share a city and branch with >= 100,000 each?",
            SqlConcept = "Self JOIN (accounts a1 JOIN accounts a2) + Non-equi condition",
            Description = "Uses a self-join with a1.customer_id < a2.customer_id to avoid duplicate mirrored pairs.",
            Sql = """
                SELECT
                    b.branch_name,
                    c1.city,
                    CONCAT(c1.first_name, ' ', c1.last_name) AS customer_one,
                    a1.current_balance AS balance_one,
                    CONCAT(c2.first_name, ' ', c2.last_name) AS customer_two,
                    a2.current_balance AS balance_two
                FROM accounts a1
                INNER JOIN accounts a2 ON a1.branch_id = a2.branch_id AND a1.customer_id < a2.customer_id
                INNER JOIN customers c1 ON a1.customer_id = c1.customer_id
                INNER JOIN customers c2 ON a2.customer_id = c2.customer_id AND c1.city = c2.city
                INNER JOIN branches b ON a1.branch_id = b.branch_id
                WHERE a1.current_balance >= 100000.00
                  AND a2.current_balance >= 100000.00
                  AND a1.account_status = 'ACTIVE'
                  AND a2.account_status = 'ACTIVE'
                ORDER BY b.branch_name, (a1.current_balance + a2.current_balance) DESC
                LIMIT 20;
                """
        },

        // --- 2. Account Analytics ---
        new()
        {
            Key = "acct-product-distribution",
            Section = "Account Analytics",
            Title = "Q7. Account Portfolio by Product Type",
            BusinessQuestion = "What is the count, total, average, min, and max balance per account type?",
            SqlConcept = "LEFT JOIN + COUNT, SUM, AVG, MIN, MAX, COALESCE",
            Description = "Provides full deposit distribution across Savings, Current, and Fixed Deposit.",
            Sql = """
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
                LEFT JOIN accounts a ON atp.account_type_id = a.account_type_id
                GROUP BY atp.account_type_id, atp.type_name, atp.minimum_balance, atp.interest_rate
                ORDER BY total_balance DESC;
                """
        },
        new()
        {
            Key = "acct-right-join-audit",
            Section = "Account Analytics",
            Title = "Q8. 2026 Product Coverage Audit",
            BusinessQuestion = "Are all defined account types represented among accounts opened in 2026?",
            SqlConcept = "RIGHT JOIN + YEAR()",
            Description = "Demonstrates RIGHT JOIN preserving every account_types lookup row.",
            Sql = """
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
                """
        },
        new()
        {
            Key = "acct-multi-high-bal",
            Section = "Account Analytics",
            Title = "Q9. Multi-Account High-Balance Customers",
            BusinessQuestion = "Which customers maintain >= 2 accounts and >= 50,000 combined balance?",
            SqlConcept = "INNER JOIN + GROUP BY + HAVING",
            Description = "Filters grouped customer portfolios after aggregation using HAVING.",
            Sql = """
                SELECT
                    c.customer_id,
                    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                    COUNT(a.account_id) AS account_count,
                    SUM(a.current_balance) AS combined_balance,
                    ROUND(AVG(a.current_balance), 2) AS avg_account_balance
                FROM customers c
                INNER JOIN accounts a ON c.customer_id = a.customer_id
                GROUP BY c.customer_id, c.first_name, c.last_name
                HAVING COUNT(a.account_id) >= 2 AND SUM(a.current_balance) >= 50000.00
                ORDER BY combined_balance DESC
                LIMIT 25;
                """
        },
        new()
        {
            Key = "acct-threshold-txns",
            Section = "Account Analytics",
            Title = "Q10. Accounts With Large Transactions (75K–500K)",
            BusinessQuestion = "Which active accounts had single transactions between 75,000 and 500,000?",
            SqlConcept = "IN Subquery + BETWEEN",
            Description = "Uses a correlated-free IN subquery with BETWEEN range predicate.",
            Sql = """
                SELECT
                    a.account_id,
                    a.account_number,
                    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                    atp.type_name AS account_type,
                    a.current_balance
                FROM accounts a
                INNER JOIN customers c ON a.customer_id = c.customer_id
                INNER JOIN account_types atp ON a.account_type_id = atp.account_type_id
                WHERE a.account_status = 'ACTIVE'
                  AND a.account_id IN (
                      SELECT DISTINCT t.account_id
                      FROM transactions t
                      WHERE t.transaction_status = 'COMPLETED'
                        AND t.amount BETWEEN 75000.00 AND 500000.00
                  )
                ORDER BY a.current_balance DESC
                LIMIT 25;
                """
        },
        new()
        {
            Key = "acct-below-min-bal",
            Section = "Account Analytics",
            Title = "Q11. Minimum Balance Shortfall Accounts",
            BusinessQuestion = "Which active accounts are currently below their product minimum balance?",
            SqlConcept = "Multi-table INNER JOIN + Arithmetic Shortfall",
            Description = "Flags active accounts needing fee review or customer funding alert.",
            Sql = """
                SELECT
                    a.account_number,
                    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                    b.branch_name,
                    atp.type_name AS account_type,
                    atp.minimum_balance,
                    a.current_balance,
                    ROUND(atp.minimum_balance - a.current_balance, 2) AS shortfall
                FROM accounts a
                INNER JOIN customers c ON a.customer_id = c.customer_id
                INNER JOIN branches b ON a.branch_id = b.branch_id
                INNER JOIN account_types atp ON a.account_type_id = atp.account_type_id
                WHERE a.account_status = 'ACTIVE'
                  AND a.current_balance < atp.minimum_balance
                ORDER BY shortfall DESC;
                """
        },

        // --- 3. Transaction Analytics ---
        new()
        {
            Key = "txn-monthly-summary",
            Section = "Transaction Analytics",
            Title = "Q12. Monthly Cash Flow & Deposits vs Withdrawals",
            BusinessQuestion = "How do monthly deposits, withdrawals, transfers, and net flows trend?",
            SqlConcept = "View (monthly_transaction_summary)",
            Description = "Queries the pre-aggregated monthly_transaction_summary view.",
            Sql = """
                SELECT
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
                """
        },
        new()
        {
            Key = "txn-above-avg-volume",
            Section = "Transaction Analytics",
            Title = "Q13. High-Activity Accounts (Above-Average Volume)",
            BusinessQuestion = "Which accounts have more completed transactions than the average account?",
            SqlConcept = "CTE (WITH) + Subquery Comparison",
            Description = "Computes per-account activity in a CTE, then compares against mean activity.",
            Sql = """
                WITH account_txn_stats AS (
                    SELECT
                        a.account_id,
                        a.account_number,
                        CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                        COUNT(t.transaction_id) AS txn_count,
                        COALESCE(SUM(t.amount), 0.00) AS total_volume
                    FROM accounts a
                    INNER JOIN customers c ON a.customer_id = c.customer_id
                    INNER JOIN transactions t ON a.account_id = t.account_id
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
                """
        },
        new()
        {
            Key = "txn-mom-lag-lead",
            Section = "Transaction Analytics",
            Title = "Q14. Month-over-Month Volume Comparison",
            BusinessQuestion = "How does each month's gross transaction volume compare to previous & next months?",
            SqlConcept = "CTE + Window Functions: LAG() & LEAD()",
            Description = "Calculates MoM volume change percentage using LAG() and previews next month with LEAD().",
            Sql = """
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
                        END, 2
                    ) AS mom_growth_pct
                FROM monthly_totals
                ORDER BY month_label ASC;
                """
        },
        new()
        {
            Key = "txn-largest-per-customer",
            Section = "Transaction Analytics",
            Title = "Q15. Largest Single Transaction per Customer",
            BusinessQuestion = "What is the largest completed transaction executed by each customer?",
            SqlConcept = "CTE + ROW_NUMBER() OVER (PARTITION BY customer_id ORDER BY amount DESC)",
            Description = "Partitions transactions by customer and extracts the top row per partition.",
            Sql = """
                WITH ranked_customer_txns AS (
                    SELECT
                        c.customer_id,
                        CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                        a.account_number,
                        tt.type_name AS transaction_type,
                        t.amount,
                        t.transaction_date,
                        t.reference_number,
                        ROW_NUMBER() OVER (PARTITION BY c.customer_id ORDER BY t.amount DESC, t.transaction_date DESC) AS rn
                    FROM customers c
                    INNER JOIN accounts a ON c.customer_id = a.customer_id
                    INNER JOIN transactions t ON a.account_id = t.account_id
                    INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                    WHERE t.transaction_status = 'COMPLETED'
                )
                SELECT customer_id, customer_name, account_number, transaction_type, amount AS largest_amount, transaction_date, reference_number
                FROM ranked_customer_txns
                WHERE rn = 1
                ORDER BY largest_amount DESC
                LIMIT 25;
                """
        },
        new()
        {
            Key = "txn-running-total",
            Section = "Transaction Analytics",
            Title = "Q16. Running Cumulative Cash Flow per Account",
            BusinessQuestion = "How does the cumulative net transaction flow evolve over time per account?",
            SqlConcept = "Window Function: SUM() OVER (PARTITION BY account_id ORDER BY transaction_date)",
            Description = "Produces a bank-statement-style running total across chronological transactions.",
            Sql = """
                SELECT
                    a.account_number,
                    t.transaction_id,
                    DATE(t.transaction_date) AS txn_date,
                    tt.type_name AS transaction_type,
                    CASE WHEN tt.type_name IN ('DEPOSIT', 'TRANSFER_IN') THEN t.amount ELSE -t.amount END AS signed_amount,
                    SUM(CASE WHEN tt.type_name IN ('DEPOSIT', 'TRANSFER_IN') THEN t.amount ELSE -t.amount END)
                        OVER (PARTITION BY a.account_id ORDER BY t.transaction_date ASC, t.transaction_id ASC) AS running_net_flow
                FROM transactions t
                INNER JOIN accounts a ON t.account_id = a.account_id
                INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                WHERE t.transaction_status = 'COMPLETED'
                  AND a.account_id <= 10
                ORDER BY a.account_number, t.transaction_date ASC, t.transaction_id ASC
                LIMIT 40;
                """
        },
        new()
        {
            Key = "txn-customer-inflow-outflow",
            Section = "Transaction Analytics",
            Title = "Q17. Customer Inflow vs Outflow Analysis",
            BusinessQuestion = "Which customers exhibit the highest gross cash inflow and outflow?",
            SqlConcept = "CTE + Conditional Aggregation",
            Description = "Separates credits and debits per customer using conditional SUM(CASE).",
            Sql = """
                WITH customer_flows AS (
                    SELECT
                        c.customer_id,
                        CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                        COUNT(t.transaction_id) AS txn_count,
                        SUM(CASE WHEN tt.type_name IN ('DEPOSIT', 'TRANSFER_IN') THEN t.amount ELSE 0.00 END) AS total_inflow,
                        SUM(CASE WHEN tt.type_name IN ('WITHDRAWAL', 'TRANSFER_OUT') THEN t.amount ELSE 0.00 END) AS total_outflow
                    FROM customers c
                    INNER JOIN accounts a ON c.customer_id = a.customer_id
                    INNER JOIN transactions t ON a.account_id = t.account_id
                    INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                    WHERE t.transaction_status = 'COMPLETED'
                    GROUP BY c.customer_id, c.first_name, c.last_name
                )
                SELECT customer_id, customer_name, txn_count, total_inflow, total_outflow,
                       ROUND(total_inflow - total_outflow, 2) AS net_flow
                FROM customer_flows
                ORDER BY (total_inflow + total_outflow) DESC
                LIMIT 25;
                """
        },

        // --- 4. Loan Analytics ---
        new()
        {
            Key = "loan-category-totals",
            Section = "Loan Analytics",
            Title = "Q18. Loan Book Totals by Category",
            BusinessQuestion = "What is the sanctioned principal, repaid total, and outstanding debt by loan type?",
            SqlConcept = "View (loan_outstanding_summary) + GROUP BY + AVG/SUM",
            Description = "Aggregates loan exposure and repayment progress per loan product.",
            Sql = """
                SELECT
                    loan_type,
                    COUNT(loan_id) AS loan_count,
                    SUM(principal_amount) AS total_principal,
                    ROUND(AVG(interest_rate), 2) AS avg_interest_rate,
                    SUM(total_payable) AS total_payable,
                    SUM(total_paid) AS total_repaid,
                    SUM(outstanding_balance) AS total_outstanding
                FROM loan_outstanding_summary
                GROUP BY loan_type
                ORDER BY total_principal DESC;
                """
        },
        new()
        {
            Key = "loan-top-outstanding",
            Section = "Loan Analytics",
            Title = "Q19. Highest Outstanding Active & Defaulted Loans",
            BusinessQuestion = "Which active or defaulted loans carry the highest remaining balance?",
            SqlConcept = "View + IN Filter + ORDER BY",
            Description = "Ranks open loan risk exposures using derived outstanding balances.",
            Sql = """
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
                """
        },
        new()
        {
            Key = "loan-repayment-rank",
            Section = "Loan Analytics",
            Title = "Q20. Borrower Repayment Progress Ranking",
            BusinessQuestion = "Which active borrowers have repaid the highest percentage of their total payable?",
            SqlConcept = "CTE + DENSE_RANK() + NULLIF",
            Description = "Ranks active borrowers by repayment completion ratio.",
            Sql = """
                WITH repayment_progress AS (
                    SELECT
                        loan_id, customer_name, loan_type, total_payable, total_paid, outstanding_balance,
                        ROUND((total_paid / NULLIF(total_payable, 0)) * 100, 2) AS repaid_pct
                    FROM loan_outstanding_summary
                    WHERE loan_status = 'ACTIVE'
                )
                SELECT
                    loan_id, customer_name, loan_type, total_payable, total_paid, outstanding_balance,
                    COALESCE(repaid_pct, 0.00) AS repaid_pct,
                    DENSE_RANK() OVER (ORDER BY repaid_pct DESC) AS repayment_rank
                FROM repayment_progress
                ORDER BY repaid_pct DESC, outstanding_balance ASC
                LIMIT 25;
                """
        },

        // --- 5. Branch Performance ---
        new()
        {
            Key = "branch-scorecard",
            Section = "Branch Performance",
            Title = "Q21. Comprehensive Branch Scorecard",
            BusinessQuestion = "How do all 5 branches compare across customers, accounts, deposits, loans, and txns?",
            SqlConcept = "Multiple CTEs + LEFT JOIN",
            Description = "Prevents fan-out multiplication by pre-aggregating accounts, loans, and transactions in separate CTEs.",
            Sql = """
                WITH branch_accounts AS (
                    SELECT branch_id, COUNT(DISTINCT customer_id) AS unique_customers,
                           COUNT(account_id) AS total_accounts, COALESCE(SUM(current_balance), 0.00) AS total_deposits
                    FROM accounts GROUP BY branch_id
                ),
                branch_loans AS (
                    SELECT branch_id, COUNT(loan_id) AS total_loans, COALESCE(SUM(principal_amount), 0.00) AS total_loan_principal
                    FROM loans GROUP BY branch_id
                ),
                branch_txns AS (
                    SELECT a.branch_id, COUNT(t.transaction_id) AS total_transactions, COALESCE(SUM(t.amount), 0.00) AS total_txn_volume
                    FROM accounts a INNER JOIN transactions t ON a.account_id = t.account_id
                    WHERE t.transaction_status = 'COMPLETED' GROUP BY a.branch_id
                )
                SELECT
                    b.branch_code, b.branch_name, b.city,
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
                """
        },
        new()
        {
            Key = "branch-deposit-share",
            Section = "Branch Performance",
            Title = "Q22. Branch Deposit Market Share %",
            BusinessQuestion = "What percentage of total bank deposits is managed by each branch?",
            SqlConcept = "Window Function over Aggregate: SUM(SUM(...)) OVER ()",
            Description = "Computes bank-wide share without a second pass or subquery.",
            Sql = """
                SELECT
                    b.branch_code,
                    b.branch_name,
                    COUNT(a.account_id) AS account_count,
                    COALESCE(SUM(a.current_balance), 0.00) AS branch_deposits,
                    ROUND(
                        COALESCE(SUM(a.current_balance), 0.00) * 100.0
                        / NULLIF(SUM(COALESCE(SUM(a.current_balance), 0.00)) OVER (), 0), 2
                    ) AS deposit_share_pct
                FROM branches b
                LEFT JOIN accounts a ON b.branch_id = a.branch_id
                GROUP BY b.branch_id, b.branch_code, b.branch_name
                ORDER BY branch_deposits DESC;
                """
        },

        // --- 6. Suspicious Activity & Query Optimization ---
        new()
        {
            Key = "susp-high-value",
            Section = "Suspicious Activity",
            Title = "Q23. High-Value Transactions (>= 100,000)",
            BusinessQuestion = "Which completed transactions exceed the 100,000 simulated monitoring threshold?",
            SqlConcept = "INNER JOIN + CASE Risk Classification",
            Description = "Lists high-value transactions alongside customer and account context.",
            Sql = """
                SELECT
                    t.transaction_id,
                    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                    a.account_number,
                    tt.type_name AS transaction_type,
                    t.amount,
                    t.transaction_date,
                    CASE WHEN t.amount >= 250000.00 THEN 'HIGH' ELSE 'MEDIUM' END AS risk_tier
                FROM transactions t
                INNER JOIN accounts a ON t.account_id = a.account_id
                INNER JOIN customers c ON a.customer_id = c.customer_id
                INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                WHERE t.transaction_status = 'COMPLETED'
                  AND t.amount >= 100000.00
                ORDER BY t.amount DESC;
                """
        },
        new()
        {
            Key = "susp-rapid-bursts",
            Section = "Suspicious Activity",
            Title = "Q24. Rapid Burst Transactions (<= 15 Min Gap)",
            BusinessQuestion = "Which accounts executed consecutive transactions within 15 minutes?",
            SqlConcept = "CTE + LAG() + TIMESTAMPDIFF()",
            Description = "Detects short-window transaction bursts per account.",
            Sql = """
                WITH txn_gaps AS (
                    SELECT
                        t.transaction_id, a.account_number, a.customer_id, t.amount, t.transaction_date,
                        LAG(t.transaction_date) OVER (PARTITION BY t.account_id ORDER BY t.transaction_date ASC, t.transaction_id ASC) AS prev_txn_date
                    FROM transactions t
                    INNER JOIN accounts a ON t.account_id = a.account_id
                    WHERE t.transaction_status = 'COMPLETED'
                )
                SELECT
                    transaction_id, customer_id, account_number, amount, prev_txn_date, transaction_date,
                    TIMESTAMPDIFF(MINUTE, prev_txn_date, transaction_date) AS minutes_apart
                FROM txn_gaps
                WHERE prev_txn_date IS NOT NULL
                  AND TIMESTAMPDIFF(MINUTE, prev_txn_date, transaction_date) <= 15
                ORDER BY transaction_date DESC;
                """
        },
        new()
        {
            Key = "susp-frequent-withdrawals",
            Section = "Suspicious Activity",
            Title = "Q25. Frequent Same-Day Withdrawals (>= 3/Day)",
            BusinessQuestion = "Which accounts performed 3 or more withdrawals on the same calendar day?",
            SqlConcept = "DATE() + GROUP BY + HAVING COUNT(*) >= 3",
            Description = "Flags unusual daily cash withdrawal velocity.",
            Sql = """
                SELECT
                    a.account_number,
                    CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                    DATE(t.transaction_date) AS withdrawal_day,
                    COUNT(*) AS withdrawal_count,
                    SUM(t.amount) AS total_withdrawn
                FROM transactions t
                INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                INNER JOIN accounts a ON t.account_id = a.account_id
                INNER JOIN customers c ON a.customer_id = c.customer_id
                WHERE tt.type_name = 'WITHDRAWAL' AND t.transaction_status = 'COMPLETED'
                GROUP BY a.account_id, a.account_number, c.first_name, c.last_name, DATE(t.transaction_date)
                HAVING COUNT(*) >= 3
                ORDER BY withdrawal_count DESC, total_withdrawn DESC;
                """
        },
        new()
        {
            Key = "susp-alert-matrix",
            Section = "Suspicious Activity",
            Title = "Q26. Alert Risk & Investigation Status Matrix",
            BusinessQuestion = "How are simulated monitoring alerts distributed across risk and status?",
            SqlConcept = "GROUP BY + FIELD() Custom Sort",
            Description = "Provides compliance workload breakdown by severity and review status.",
            Sql = """
                SELECT
                    risk_level,
                    investigation_status,
                    COUNT(*) AS alert_count,
                    MIN(alert_date) AS earliest_alert,
                    MAX(alert_date) AS latest_alert
                FROM suspicious_activities
                GROUP BY risk_level, investigation_status
                ORDER BY FIELD(risk_level, 'HIGH', 'MEDIUM', 'LOW'),
                         FIELD(investigation_status, 'OPEN', 'UNDER_REVIEW', 'RESOLVED', 'DISMISSED');
                """
        },
        new()
        {
            Key = "opt-explain-plan",
            Section = "Suspicious Activity",
            Title = "Q27. Index Execution Plan (EXPLAIN ANALYZE)",
            BusinessQuestion = "Does account statement filtering use our composite index idx_transactions_account_date?",
            SqlConcept = "Query Optimization: EXPLAIN ANALYZE",
            Description = "Live MySQL execution plan proving index range scan efficiency.",
            Sql = """
                EXPLAIN ANALYZE
                SELECT transaction_id, amount, transaction_date, reference_number
                FROM transactions
                WHERE account_id = 1
                  AND transaction_date >= '2026-06-01 00:00:00'
                ORDER BY transaction_date DESC;
                """
        }
    ];

    public IReadOnlyList<AnalyticsQueryDefinitionDto> GetCatalog() => Catalog;

    public async Task<AnalyticsQueryResultDto> RunQueryAsync(string queryKey)
    {
        var def = Catalog.FirstOrDefault(q => string.Equals(q.Key, queryKey, StringComparison.OrdinalIgnoreCase))
                  ?? throw new BusinessRuleException($"Unknown analytics query key '{queryKey}'.", 404);

        var sw = Stopwatch.StartNew();
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new MySqlCommand(def.Sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();

        var columns = new List<string>();
        for (var i = 0; i < reader.FieldCount; i++)
            columns.Add(reader.GetName(i));

        var rows = new List<Dictionary<string, object?>>();
        while (await reader.ReadAsync())
        {
            var row = new Dictionary<string, object?>(StringComparer.Ordinal);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                var val = await reader.IsDBNullAsync(i) ? null : reader.GetValue(i);
                row[columns[i]] = val;
            }
            rows.Add(row);
        }

        sw.Stop();
        return new AnalyticsQueryResultDto
        {
            Metadata = def,
            Columns = columns,
            Rows = rows,
            ExecutionMs = sw.ElapsedMilliseconds
        };
    }

    public async Task<IEnumerable<dynamic>> GetBranchProcedureSummaryAsync(int? branchId)
    {
        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync(
            "GetBranchAccountSummary",
            new { p_branch_id = branchId },
            commandType: CommandType.StoredProcedure);
    }
}
