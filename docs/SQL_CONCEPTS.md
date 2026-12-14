# BANKWISE — SQL Concepts & Query Reference

This document maps every ANSI SQL and MySQL 8.0 feature implemented in `database/05_business_queries.sql`, `database/06_views.sql`, `database/07_procedures.sql`, and `database/03_constraints_indexes.sql` to real banking questions.

---

## 1. Concept Coverage Matrix

| SQL Concept | Where Demonstrated |
|---|---|
| `SELECT`, `DISTINCT`, `WHERE`, `ORDER BY`, `LIMIT` | Q1, Q2, Q3, Q4 |
| `BETWEEN`, `IN`, `LIKE`, `IS NULL` | Q1 (`IN`, `LIKE`), Q2 (`IS NULL`), Q10 (`BETWEEN`), Q20 (`IN`) |
| String/Date/Math Functions (`UPPER`, `LOWER`, `CONCAT`, `DATE`, `MONTH`, `YEAR`, `ROUND`, `COALESCE`, `TIMESTAMPDIFF`) | Q1, Q4, Q7, Q12, Q14, Q17, Q25 |
| Aggregate Functions (`COUNT`, `SUM`, `AVG`, `MIN`, `MAX`) | Q7, Q9, Q12, Q18, Q19, Q27 |
| `INNER JOIN` | Q6, Q7, Q9, Q10, Q11, Q15, Q16, Q17, Q18 |
| `LEFT JOIN` | Q2, Q7, Q11, Q22, Q23, Q24, Views 1 & 3 |
| `RIGHT JOIN` | Q8 |
| Self `JOIN` | Q6 |
| `GROUP BY` and `HAVING` | Q7, Q9, Q18, Q19, Q26, Q27 |
| Subqueries (Scalar, `IN`, `NOT IN`) | Q3, Q4, Q10, Q13 |
| Common Table Expressions (`WITH` / CTEs) | Q13, Q14, Q15, Q17, Q21, Q22, Q25 |
| Window Functions (`ROW_NUMBER`, `RANK`, `DENSE_RANK`, `LAG`, `LEAD`, `SUM() OVER()`, `PARTITION BY`) | Q5, Q14, Q15, Q16, Q21, Q23, Q25 |
| Views (`CREATE OR REPLACE VIEW`) | `customer_account_summary`, `monthly_transaction_summary`, `loan_outstanding_summary` |
| Stored Procedures (`DELIMITER`, `IN` parameters) | `GetCustomerTransactionHistory`, `GetBranchAccountSummary` |
| Indexes (`UNIQUE`, composite B-Tree) & `EXPLAIN` / `EXPLAIN ANALYZE` | `03_constraints_indexes.sql`, Q28 |
| ACID Database Transactions (`BEGIN`, `SELECT ... FOR UPDATE`, `COMMIT`, `ROLLBACK`) | `TransactionRepository.cs` (Transfer, Deposit, Withdrawal, Loan Repayment) |

---

## 2. Views (`06_views.sql`)

1. **`customer_account_summary`**: Aggregates per-customer account count, active count, total balance, average balance, and latest account opening date using `LEFT JOIN` and `COALESCE` so customers without accounts still appear with `0.00`.
2. **`monthly_transaction_summary`**: Groups completed ledger entries by `YEAR(transaction_date)` and `MONTH(transaction_date)` with conditional `SUM(CASE ...)` pillars for deposits, withdrawals, transfers out/in, and net cash flow.
3. **`loan_outstanding_summary`**: Computes `total_payable` (`principal_amount * (1 + (interest_rate / 100) * (tenure_months / 12))`), subtracts completed repayments from `loan_payments`, and returns `outstanding_balance` dynamically without storing redundant calculated state.

---

## 3. Stored Procedures (`07_procedures.sql`)

1. **`GetCustomerTransactionHistory(p_customer_id, p_start_date, p_end_date)`**: Joins `transactions`, `accounts`, `account_types`, `branches`, and `transaction_types` for a given customer, supporting optional nullable date bounds.
2. **`GetBranchAccountSummary(p_branch_id)`**: Summarizes account count, active count, total deposits, and average balance per branch and account type (pass `NULL` for all branches).

---

## 4. Index Rationale (`03_constraints_indexes.sql`)

| Index | Columns | Why It Matters |
|---|---|---|
| `uq_customers_email` | `(email)` | Turns email search/validation from `O(N)` table scan into `O(log N)` unique B-Tree lookup (`const` access in `EXPLAIN`). |
| `uq_accounts_number` | `(account_number)` | Instant lookup during teller deposits, withdrawals, and transfers. |
| `idx_transactions_account_date` | `(account_id, transaction_date)` | Composite index matching both account statement pagination (`WHERE account_id = ? ORDER BY transaction_date DESC`) and burst-detection `LAG()` partitioning. |
| `idx_transactions_date_status` | `(transaction_date, transaction_status)` | Speeds up date-range filters and monthly dashboard summaries. |
| `idx_loans_customer_status` | `(customer_id, loan_status)` | Accelerates customer loan lookup and active loan filtering. |
| `idx_suspicious_status_risk_date` | `(investigation_status, risk_level, alert_date)` | Optimizes dashboard open-alert counts and compliance triage sorting. |

---

## 5. Query Catalog (`05_business_queries.sql`)

- **Q1–Q6 (Customer Analytics)**: City/year directory, zero-transaction customers (`LEFT JOIN + IS NULL`), loan cross-sell prospects (`NOT IN`), above-average balance customers (scalar subquery), wealth rankings (`ROW_NUMBER`, `RANK`, `DENSE_RANK`), and co-city branch peer pairs (`Self JOIN`).
- **Q7–Q11 (Account Analytics)**: Product distribution, `RIGHT JOIN` product audit, multi-account high-balance customers (`GROUP BY + HAVING`), high-value transaction accounts (`BETWEEN` + subquery), and minimum-balance shortfall monitoring.
- **Q12–Q18 (Transaction Analytics)**: Monthly deposits vs. withdrawals, high-volume accounts (CTE + subquery), MoM growth % (`LAG` & `LEAD`), largest transaction per customer (`ROW_NUMBER() OVER (PARTITION BY ...)`), running cumulative balance (`SUM() OVER()`), inflow/outflow summary (CTE), and status breakdown.
- **Q19–Q21 (Loan Analytics)**: Portfolio totals by category, top active/defaulted outstanding loans, and borrower repayment completion ranking (`DENSE_RANK`).
- **Q22–Q23 (Branch Performance)**: Multi-CTE branch scorecard (customers, accounts, deposits, loans, transactions) and branch deposit market share % (`SUM() OVER()`).
- **Q24–Q28 (Suspicious Activity & Optimization)**: SQL-based detection rules (transactions `>= 100,000`, 15-minute rapid bursts via `LAG()` + `TIMESTAMPDIFF`, `>= 3` same-day withdrawals), alert matrix summary, and `EXPLAIN` / `EXPLAIN ANALYZE` verification.
