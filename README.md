# BANKWISE — Banking Operations and SQL Analytics System

**Live Deployed Demo:** https://bankwise-web-production.up.railway.app/login.html

**BANKWISE** is a three-tier internal banking operations portal and SQL analytics platform built with **ASP.NET Core 8 Web API**, **Dapper / ADO.NET**, **MySQL 8.0+**, and **HTML5 / CSS3 / Vanilla JavaScript / Chart.js**.

Designed as a portfolio project demonstrating practical **ANSI SQL**, **relational database design (3NF)**, **ACID transactions**, and **backend API engineering** without hiding SQL behind an ORM.

---

## 1. Problem Statement

Many entry-level banking CRUD projects rely heavily on ORMs that obscure the underlying SQL, store derived balances inconsistently, and lack analytical reporting. Financial operations require:
- Strict referential integrity and constraints (`PK`, `FK`, `UNIQUE`, `CHECK`, `DECIMAL(15,2)`).
- Atomic multi-step ledger updates (`BEGIN` / `FOR UPDATE` / `COMMIT` / `ROLLBACK`) so failed transfers never leave partial balances.
- Analytical SQL queries (joins, CTEs, window functions, views, stored procedures, and index optimization) integrated directly into the application.

---

## 2. Objectives

1. Design a clean **3NF relational schema** (`bankwise_db`, 11 normalized tables) for banking operations.
2. Execute **explicit, parameterized SQL** through `Dapper` + `MySqlConnector` (no Entity Framework Core).
3. Implement **employee authentication (PBKDF2 + JWT)** with Role-Based Access Control (`ADMIN`, `MANAGER`, `TELLER`, `ANALYST`).
4. Deliver an interactive **SQL Analytics Workbench** executing **27 live SQL queries** and **2 stored procedures** against MySQL.

---

## 3. Core Features

- **Operations Dashboard:** Live KPI cards and 4 Chart.js visualizations powered by SQL aggregations and `monthly_transaction_summary`.
- **Customer Management:** Search by name, email, city, or ID; add/edit customers; view individual customer profiles with accounts and stored-procedure transaction history (`GetCustomerTransactionHistory`).
- **Account Management:** Open accounts with minimum-balance validation, prevent duplicate account numbers, filter by type/status, view account ledgers, and manage account status (`ADMIN`/`MANAGER`).
- **Transaction Management:** Deposits, withdrawals, and **ACID atomic transfers** (`SELECT ... FOR UPDATE`, insufficient balance rollback, self-transfer guard), plus date/type/status filtering.
- **Loan Management:** Sanction loans, view repayment schedules, record payments transactionally, and compute outstanding balances via `loan_outstanding_summary` (auto-closing loans upon full repayment).
- **SQL Analytics Workbench:** 6 analytical categories executing 27 live SQL queries (joins, subqueries, CTEs, window functions, views, and `EXPLAIN ANALYZE`), complete with business questions, SQL code viewer, latency timings, and charts.
- **Simulated Suspicious Activity Monitoring:** Rule-based SQL scans detecting high-value transactions (`>= 100,000`), 15-minute rapid bursts (`LAG()` + `TIMESTAMPDIFF`), and frequent same-day withdrawals. *(Simulated monitoring rules only — not proof of fraud or real AML compliance.)*

---

## 4. Technology Stack

| Layer | Technology |
|---|---|
| **Frontend** | HTML5, CSS3, Vanilla JavaScript (ES6 Modules), Chart.js 4 |
| **Backend** | C#, .NET 8, ASP.NET Core Web API, Dapper, MySqlConnector |
| **Database** | MySQL 8.0+ / 26.10.0 (`InnoDB`, `utf8mb4`) |
| **Auth & Security** | PBKDF2-HMAC-SHA256 password hashing, JWT Bearer tokens, RBAC |
| **Testing & Tools** | Python integration suite, MySQL Workbench, Swagger/OpenAPI, Git |

---

## 5. Architecture Diagram

```text
+-------------------------------------------------------------------+
|                   LAYER 1: PRESENTATION LAYER                     |
|   HTML5  |  CSS3  |  Vanilla JavaScript (ES6)  |  Chart.js        |
+---------------------------------+---------------------------------+
                                  |  HTTP / JSON + Bearer JWT
                                  v
+-------------------------------------------------------------------+
|                  LAYER 2: BUSINESS LOGIC LAYER                    |
|   ASP.NET Core 8 Web API (Controllers -> Repositories -> Dapper)  |
|   Explicit Parameterized SQL + ACID MySqlTransaction Management   |
+---------------------------------+---------------------------------+
                                  |  MySqlConnector
                                  v
+-------------------------------------------------------------------+
|                    LAYER 3: DATABASE LAYER                        |
|   MySQL (bankwise_db): 11 Tables, 3 Views, 2 Stored Procedures,   |
|   Composite B-Tree Indexes, Constraints & 28 Analytical Queries   |
+-------------------------------------------------------------------+
```

Detailed explanation: [docs/PROJECT_ARCHITECTURE.md](docs/PROJECT_ARCHITECTURE.md)

---

## 6. Database Schema & ER Diagram

`bankwise_db` consists of **11 normalized tables (3NF)**:
1. `branches` — Bank branch directory (`branch_code` unique).
2. `account_types` — Savings, Current, and Fixed Deposit rules (`minimum_balance`, `interest_rate`).
3. `customers` — Customer master data (`email` and `phone` unique).
4. `accounts` — Customer accounts linked to branches and account types (`account_number` unique, `current_balance >= 0`).
5. `transaction_types` — Lookup table (`DEPOSIT`, `WITHDRAWAL`, `TRANSFER_OUT`, `TRANSFER_IN`).
6. `transactions` — Immutable financial ledger (`amount > 0`, unique `reference_number`).
7. `beneficiaries` — Saved external payees per customer.
8. `loans` — Customer loan originations (`HOME`, `PERSONAL`, `EDUCATION`, `AUTO`, `BUSINESS`).
9. `loan_payments` — Repayment installments linked to `loans`.
10. `suspicious_activities` — Simulated SQL monitoring alerts (`LOW`, `MEDIUM`, `HIGH`).
11. `employees` — Portal staff accounts, PBKDF2 password hashes, and RBAC roles.

- Full schema & normalization rationale: [docs/DATABASE_DESIGN.md](docs/DATABASE_DESIGN.md)
- Entity Relationship Diagram (Mermaid): [docs/ER_DIAGRAM.md](docs/ER_DIAGRAM.md)

---

## 7. SQL Concepts Demonstrated

Detailed catalog & mapping: [docs/SQL_CONCEPTS.md](docs/SQL_CONCEPTS.md)

- **Basic SQL & Functions:** `SELECT DISTINCT`, `IN`, `BETWEEN`, `LIKE`, `IS NULL`, `UPPER`, `LOWER`, `CONCAT`, `DATE`, `MONTH`, `YEAR`, `ROUND`, `COALESCE`
- **Joins:** `INNER JOIN`, `LEFT JOIN`, `RIGHT JOIN`, Self `JOIN`
- **Aggregates:** `COUNT`, `SUM`, `AVG`, `MIN`, `MAX`, `GROUP BY`, `HAVING`
- **Subqueries:** Scalar subqueries, `IN`, `NOT IN`
- **CTEs (`WITH`):** Multi-CTE branch scorecard, customer cash-flow summaries, above-average account detection
- **Window Functions:** `ROW_NUMBER()`, `RANK()`, `DENSE_RANK()`, `LAG()`, `LEAD()`, `SUM() OVER()`, `PARTITION BY`
- **Views:** `customer_account_summary`, `monthly_transaction_summary`, `loan_outstanding_summary`
- **Stored Procedures:** `GetCustomerTransactionHistory`, `GetBranchAccountSummary`
- **Indexes & Query Plans:** Composite indexes `(account_id, transaction_date)` and `EXPLAIN` / `EXPLAIN ANALYZE`

### Example SQL — Month-over-Month Growth (`LAG` & `LEAD` over CTE)

```sql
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
        ((gross_volume - LAG(gross_volume) OVER (ORDER BY month_label))
         / NULLIF(LAG(gross_volume) OVER (ORDER BY month_label), 0)) * 100, 2
    ) AS mom_growth_pct
FROM monthly_totals
ORDER BY month_label ASC;
```

---

## 8. Screenshots

> *(Screenshots captured from the running BANKWISE portal on `http://127.0.0.1:5080`.)*

- **Operations Dashboard:** ![Dashboard](docs/screenshots/dashboard.png)
- **Loan Management:** ![Loans](docs/screenshots/loans.png)

---

## 9. Database & Application Setup Instructions

### Step 1: Initialize MySQL Database (`bankwise_db`)
Run the SQL scripts in `database/` in order via MySQL Workbench or `mysql` CLI:
1. `database/01_create_database.sql`
2. `database/02_create_tables.sql`
3. `database/03_constraints_indexes.sql`
4. `database/04_sample_data.sql` *(Seeds 300 customers, 5 branches, 3 account types, 400 accounts, 1,500 transactions, 100 beneficiaries, 60 loans, 300 loan payments, 30 alerts, 4 demo employees)*
5. `database/06_views.sql`
6. `database/07_procedures.sql`
7. *(Optional verification)* `database/05_business_queries.sql`

### Step 2: Configure Backend Connection
Copy `backend/Bankwise.Api/appsettings.example.json` to `backend/Bankwise.Api/appsettings.json` (git-ignored) and set your MySQL connection string and JWT secret (or set `BANKWISE_DB_CONN` and `BANKWISE_JWT_SECRET` environment variables).

### Step 3: Run the Application
```powershell
cd backend/Bankwise.Api
dotnet run --urls http://127.0.0.1:5080
```
Open `http://127.0.0.1:5080/login.html` in your browser (Swagger UI available in Development at `/swagger`).

### Demo Employee Credentials
| Username | Password | Role |
|---|---|---|
| `admin` | `Admin@123` | `ADMIN` |
| `manager` | `Manager@123` | `MANAGER` |
| `teller` | `Teller@123` | `TELLER` |
| `analyst` | `Analyst@123` | `ANALYST` |

---

## 10. API Documentation

| Endpoint | Method | Role(s) | Description |
|---|---|---|---|
| `/api/health` | `GET` | Public | Verifies MySQL connection |
| `/api/auth/login` | `POST` | Public | Authenticates staff & returns JWT |
| `/api/dashboard/summary` | `GET` | Authenticated | Live KPIs, chart series & open alerts |
| `/api/customers` | `GET`, `POST` | Read: All / Write: Teller+ | Search or create customer |
| `/api/customers/{id}` | `GET`, `PUT` | Read: All / Write: Teller+ | Profile + `GetCustomerTransactionHistory` |
| `/api/accounts` | `GET`, `POST` | Read: All / Write: Teller+ | Filter or open account (prevents duplicates) |
| `/api/accounts/{id}/status` | `PATCH` | `ADMIN`, `MANAGER` | Freeze / Close / Activate account |
| `/api/transactions` | `GET` | Authenticated | Search & date-filter ledger |
| `/api/transactions/deposit` | `POST` | `ADMIN`, `MANAGER`, `TELLER` | Transactional deposit |
| `/api/transactions/withdraw` | `POST` | `ADMIN`, `MANAGER`, `TELLER` | Balance-checked withdrawal |
| `/api/transactions/transfer` | `POST` | `ADMIN`, `MANAGER`, `TELLER` | ACID transfer (`FOR UPDATE` + rollback) |
| `/api/loans` | `GET`, `POST` | Read: All / Write: Teller+ | List (`loan_outstanding_summary`) or register loan |
| `/api/loans/{id}/payments` | `POST` | `ADMIN`, `MANAGER`, `TELLER` | Record payment & auto-close when paid off |
| `/api/analytics/catalog` | `GET` | Authenticated | List 27 SQL analytics queries |
| `/api/analytics/run/{key}` | `GET` | Authenticated | Execute query & return rows + timing |
| `/api/analytics/branch-procedure` | `GET` | Authenticated | Call `GetBranchAccountSummary` |
| `/api/suspicious/scan` | `POST` | `ADMIN`, `MANAGER`, `ANALYST` | Run SQL pattern scan for alerts |

---

## 11. Testing Instructions

With the API server running on `http://127.0.0.1:5080`:
```powershell
python tests/integration_test.py
```
Covers employee auth, RBAC enforcement, customer CRUD, duplicate account rejection, deposit/withdrawal math, atomic transfers, insufficient-balance rollback verification, loan repayment & auto-closure, stored procedures, and all 27 SQL analytics queries.

---

## 12. Interview Demonstration Workflow (3-Minute Walkthrough)

1. **Database & ER Design (`docs/ER_DIAGRAM.md`)**: Walk through why `account_types`, `branches`, `loan_payments`, and `suspicious_activities` are separated in 3NF and why `ON DELETE RESTRICT` protects financial ledgers.
2. **Atomic Fund Transfer (`TransactionRepository.cs`)**: Show how `TransferAsync` opens a `MySqlTransaction`, locks both accounts in ascending `account_id` order (`FOR UPDATE`), checks sufficient balance, updates both balances, inserts paired `TRANSFER_OUT` / `TRANSFER_IN` rows, and rolls back on failure.
3. **Live SQL Analytics (`analytics.html`)**: Execute **Q14 (`LAG`/`LEAD`)**, **Q15 (`ROW_NUMBER() OVER (PARTITION BY)`)**, **Q21 (Multi-CTE Branch Scorecard)**, and **Q27 (`EXPLAIN ANALYZE`)** live against MySQL.

---

## 13. Future Improvements

- Scheduled daily interest accrual batch job for `SAVINGS` and `FIXED_DEPOSIT` accounts.
- Pagination & CSV export on transaction ledgers and SQL analytics tables.
- Audit log table recording employee actions (`ADMIN` status overrides, alert resolutions).
