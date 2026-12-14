# BANKWISE — Project Architecture

## 1. Overview

**BANKWISE** is a Banking Operations and SQL Analytics System designed using a clean **three-tier architecture**. Its primary engineering goal is to keep SQL transparent, parameterized, and central to every operation—demonstrating real relational database mastery rather than hiding SQL behind an ORM.

```
+-------------------------------------------------------------------+
|                   LAYER 1: PRESENTATION LAYER                     |
|   HTML5  |  CSS3  |  Vanilla JavaScript (ES6)  |  Chart.js        |
|   Pages: Login, Dashboard, Customers, Accounts, Transactions,     |
|          Loans, SQL Analytics, Suspicious Activity, Settings      |
+---------------------------------+---------------------------------+
                                  |  HTTPS / HTTP (JSON + Bearer JWT)
                                  v
+-------------------------------------------------------------------+
|                  LAYER 2: BUSINESS LOGIC LAYER                    |
|   ASP.NET Core 8 Web API (C#)                                     |
|   - Controllers (REST endpoints, DTO binding, Auth attributes)    |
|   - Services    (Business rules, validation, RBAC, transfer flow) |
|   - Repositories(Explicit parameterized SQL via Dapper & ADO.NET) |
|   - Data        (MySQL connection factory & transaction manager)  |
+---------------------------------+---------------------------------+
                                  |  MySqlConnector (Parameterized SQL)
                                  v
+-------------------------------------------------------------------+
|                    LAYER 3: DATABASE LAYER                        |
|   MySQL 8.0+ (bankwise_db)                                        |
|   - 11 Normalized Tables (3NF) with PK, FK, UNIQUE, CHECK rules   |
|   - Secondary Indexes for search & analytics performance          |
|   - 3 Views + 2 Stored Procedures + 25+ Analytical SQL Queries    |
|   - ACID Database Transactions for transfers & loan repayments    |
+-------------------------------------------------------------------+
```

---

## 2. Why This Architecture?

| Design Choice | Reasoning |
|---|---|
| **Three-tier monolith** | Keeps deployment and debugging simple for an internal operations portal without microservices, Redis, or message-queue overhead. |
| **Dapper + ADO.NET instead of EF Core** | Every SQL query (`JOIN`, `CTE`, window function, `GROUP BY`, `EXPLAIN`, stored procedure, `BEGIN/COMMIT/ROLLBACK`) is written explicitly and remains visible in the repository layer. |
| **MySqlConnector** | High-performance, modern async ADO.NET driver for MySQL 8.0+. |
| **Vanilla HTML/CSS/JS + Chart.js** | Zero build-tool friction, fast loading, clean separation from the API, and easy to explain end-to-end in technical interviews. |
| **JWT + PBKDF2 Password Hashing** | Secures employee endpoints with role-based access (`ADMIN`, `MANAGER`, `TELLER`, `ANALYST`) without external identity infrastructure. |

---

## 3. End-to-End Request Lifecycle (Interview Walkthrough)

Taking a **Fund Transfer** (`POST /api/transactions/transfer`) as an example:

1. **Presentation Layer (`transactions.js`)**:
   - Bank employee selects source account, destination account, amount, and description, then submits the form.
   - Frontend validates non-empty fields and positive amount, then sends a JSON `POST` request with `Authorization: Bearer <token>`.
2. **Controller (`TransactionsController.cs`)**:
   - Validates JWT token and `[Authorize(Roles = "ADMIN,MANAGER,TELLER")]`.
   - Binds input to `TransferRequestDto` and passes it to `TransactionService`.
3. **Service Layer (`TransactionService.cs`)**:
   - Verifies business rules: `amount > 0`, `sourceAccountId != destinationAccountId`.
   - Delegates atomic execution to `TransactionRepository`.
4. **Repository & Database Layer (`TransactionRepository.cs` -> MySQL)**:
   - Opens a `MySqlConnection` and calls `BeginTransactionAsync(IsolationLevel.ReadCommitted)`.
   - Locks and reads both account rows (`SELECT ... FOR UPDATE`) to prevent race conditions and verify both accounts exist and are `ACTIVE`.
   - Verifies `source.current_balance >= amount`.
   - Executes `UPDATE accounts SET current_balance = current_balance - @Amount WHERE account_id = @SourceId`.
   - Executes `UPDATE accounts SET current_balance = current_balance + @Amount WHERE account_id = @DestId`.
   - Inserts two ledger records into `transactions` (`TRANSFER_OUT` and `TRANSFER_IN`).
   - Runs suspicious activity rule checks (e.g., high-value transfer or rapid burst) and inserts an alert into `suspicious_activities` if triggered.
   - Calls `CommitAsync()` if all steps succeed, or `RollbackAsync()` inside `catch` if any check or query fails.
5. **Response**:
   - Returns HTTP `200 OK` with updated balances and reference number, or HTTP `400/409` with a clear error message while leaving account balances untouched.

---

## 4. Planned Directory Structure

```text
BANKWISE/
├── frontend/
│   ├── index.html               # Redirect / landing entry
│   ├── login.html               # Employee authentication
│   ├── dashboard.html           # KPI cards & Chart.js overview
│   ├── customers.html           # Customer CRUD & profile drawer
│   ├── accounts.html            # Account opening, filters & ledger
│   ├── transactions.html        # Deposit, withdrawal, transfer & history
│   ├── loans.html               # Loan origination & EMI/repayment tracking
│   ├── analytics.html           # 25+ live SQL analytics & query docs
│   ├── suspicious.html          # Simulated monitoring alerts & review
│   ├── settings.html            # Employee profile & detection thresholds
│   ├── css/
│   │   └── styles.css           # Navy & white enterprise UI theme
│   └── js/
│       ├── api.js               # Fetch wrapper, JWT handling, error toast
│       ├── auth.js              # Session guard & sidebar role UI
│       └── ...                  # Page-specific modules
├── backend/
│   └── Bankwise.Api/
│       ├── Controllers/
│       ├── Services/
│       ├── Repositories/
│       ├── Models/
│       ├── DTOs/
│       ├── Data/
│       ├── Program.cs
│       ├── Bankwise.Api.csproj
│       └── appsettings.example.json
├── database/
│   ├── 01_create_database.sql
│   ├── 02_create_tables.sql
│   ├── 03_constraints_indexes.sql
│   ├── 04_sample_data.sql
│   ├── 05_business_queries.sql
│   ├── 06_views.sql
│   └── 07_procedures.sql
├── tests/
├── docs/
│   ├── PROJECT_ARCHITECTURE.md
│   ├── DATABASE_DESIGN.md
│   ├── ER_DIAGRAM.md
│   └── SQL_CONCEPTS.md
├── .gitignore
└── README.md
```
