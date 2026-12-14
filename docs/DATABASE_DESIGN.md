# BANKWISE — Database Design & Normalization

## 1. Database Overview

- **Database Name:** `bankwise_db`
- **RDBMS:** MySQL 8.0+ (InnoDB engine, `utf8mb4_unicode_ci` collation)
- **Table Count:** 11 normalized tables (10 core banking domain tables + `employees` for authenticated RBAC access)
- **Financial Precision:** All monetary columns use `DECIMAL(15, 2)` and interest rates use `DECIMAL(5, 2)` to avoid IEEE-754 floating-point rounding errors.

---

## 2. Table Specifications

### 2.1 `branches`
Stores physical bank branch metadata.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `branch_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `branch_name` | `VARCHAR(100)` | `NOT NULL` | Display name |
| `branch_code` | `VARCHAR(20)` | `NOT NULL, UNIQUE` | e.g., `BW-MUM-01` |
| `city` | `VARCHAR(60)` | `NOT NULL` | Branch city |
| `address` | `VARCHAR(255)` | `NOT NULL` | Street address |

### 2.2 `account_types`
Lookup/reference table defining supported account products and rules.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `account_type_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `type_name` | `VARCHAR(50)` | `NOT NULL, UNIQUE` | `SAVINGS`, `CURRENT`, `FIXED_DEPOSIT` |
| `minimum_balance` | `DECIMAL(15,2)` | `NOT NULL, CHECK (minimum_balance >= 0)` | Minimum required balance |
| `interest_rate` | `DECIMAL(5,2)` | `NOT NULL, CHECK (interest_rate >= 0)` | Annual interest % |

### 2.3 `customers`
Stores bank customer master records.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `customer_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `first_name` | `VARCHAR(50)` | `NOT NULL` | Given name |
| `last_name` | `VARCHAR(50)` | `NOT NULL` | Family name |
| `email` | `VARCHAR(120)` | `NOT NULL, UNIQUE` | Indexed for lookup |
| `phone` | `VARCHAR(20)` | `NOT NULL, UNIQUE` | Contact number |
| `date_of_birth` | `DATE` | `NOT NULL` | DOB |
| `address` | `VARCHAR(255)` | `NOT NULL` | Residential address |
| `city` | `VARCHAR(60)` | `NOT NULL` | City |
| `created_at` | `DATETIME` | `NOT NULL, DEFAULT CURRENT_TIMESTAMP` | Onboarding timestamp |
| `customer_status` | `ENUM('ACTIVE','INACTIVE','SUSPENDED')` | `NOT NULL, DEFAULT 'ACTIVE'` | Lifecycle status |

### 2.4 `accounts`
Stores customer bank accounts linked to a branch and account type.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `account_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `customer_id` | `INT` | `NOT NULL, FK -> customers(customer_id)` | Account owner |
| `branch_id` | `INT` | `NOT NULL, FK -> branches(branch_id)` | Home branch |
| `account_type_id` | `INT` | `NOT NULL, FK -> account_types(account_type_id)` | Product type |
| `account_number` | `VARCHAR(20)` | `NOT NULL, UNIQUE` | Unique account identifier |
| `current_balance` | `DECIMAL(15,2)` | `NOT NULL, DEFAULT 0.00, CHECK (current_balance >= 0)` | Non-negative balance |
| `opening_date` | `DATE` | `NOT NULL` | Date opened |
| `account_status` | `ENUM('ACTIVE','FROZEN','CLOSED')` | `NOT NULL, DEFAULT 'ACTIVE'` | Operational state |

### 2.5 `transaction_types`
Lookup table for transaction categories.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `transaction_type_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `type_name` | `VARCHAR(30)` | `NOT NULL, UNIQUE` | `DEPOSIT`, `WITHDRAWAL`, `TRANSFER_OUT`, `TRANSFER_IN` |

### 2.6 `transactions`
Immutable ledger of account credits and debits.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `transaction_id` | `BIGINT` | `PK, AUTO_INCREMENT` | High-volume surrogate key |
| `account_id` | `INT` | `NOT NULL, FK -> accounts(account_id)` | Target account |
| `transaction_type_id` | `INT` | `NOT NULL, FK -> transaction_types(transaction_type_id)` | Category |
| `amount` | `DECIMAL(15,2)` | `NOT NULL, CHECK (amount > 0)` | Strictly positive |
| `transaction_date` | `DATETIME` | `NOT NULL, DEFAULT CURRENT_TIMESTAMP` | Execution timestamp |
| `reference_number` | `VARCHAR(40)` | `NOT NULL, UNIQUE` | Idempotent/auditable ref |
| `description` | `VARCHAR(255)` | `NULL` | Narration |
| `transaction_status` | `ENUM('COMPLETED','PENDING','FAILED','REVERSED')` | `NOT NULL, DEFAULT 'COMPLETED'` | Ledger state |

### 2.7 `beneficiaries`
Stores external/saved transfer payees registered by a customer.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `beneficiary_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `customer_id` | `INT` | `NOT NULL, FK -> customers(customer_id)` | Owner |
| `beneficiary_name` | `VARCHAR(100)` | `NOT NULL` | Payee name |
| `beneficiary_account_number` | `VARCHAR(20)` | `NOT NULL` | Payee account number |
| `bank_name` | `VARCHAR(100)` | `NOT NULL` | Payee bank |
| `created_at` | `DATETIME` | `NOT NULL, DEFAULT CURRENT_TIMESTAMP` | Added timestamp |
| *(Composite)* | | `UNIQUE (customer_id, beneficiary_account_number)` | Prevents duplicate payee |

### 2.8 `loans`
Stores customer loans originated at a branch.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `loan_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `customer_id` | `INT` | `NOT NULL, FK -> customers(customer_id)` | Borrower |
| `branch_id` | `INT` | `NOT NULL, FK -> branches(branch_id)` | Originating branch |
| `loan_type` | `ENUM('HOME','PERSONAL','EDUCATION','AUTO','BUSINESS')` | `NOT NULL` | Loan category |
| `principal_amount` | `DECIMAL(15,2)` | `NOT NULL, CHECK (principal_amount > 0)` | Sanctioned principal |
| `interest_rate` | `DECIMAL(5,2)` | `NOT NULL, CHECK (interest_rate >= 0)` | Annual rate % |
| `tenure_months` | `INT` | `NOT NULL, CHECK (tenure_months > 0)` | Duration in months |
| `loan_start_date` | `DATE` | `NOT NULL` | Disbursement date |
| `loan_status` | `ENUM('ACTIVE','CLOSED','DEFAULTED','PENDING')` | `NOT NULL, DEFAULT 'ACTIVE'` | Loan status |

### 2.9 `loan_payments`
Stores individual repayments made against a loan.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `payment_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `loan_id` | `INT` | `NOT NULL, FK -> loans(loan_id)` | Associated loan |
| `payment_amount` | `DECIMAL(15,2)` | `NOT NULL, CHECK (payment_amount > 0)` | Paid amount |
| `payment_date` | `DATETIME` | `NOT NULL, DEFAULT CURRENT_TIMESTAMP` | Payment timestamp |
| `payment_status` | `ENUM('COMPLETED','PENDING','FAILED')` | `NOT NULL, DEFAULT 'COMPLETED'` | Status |

### 2.10 `suspicious_activities`
Stores simulated rule-based monitoring alerts generated by SQL detection queries.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `alert_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `transaction_id` | `BIGINT` | `NOT NULL, FK -> transactions(transaction_id)` | Triggering transaction |
| `customer_id` | `INT` | `NOT NULL, FK -> customers(customer_id)` | Associated customer |
| `alert_reason` | `VARCHAR(255)` | `NOT NULL` | Rule description |
| `risk_level` | `ENUM('LOW','MEDIUM','HIGH')` | `NOT NULL` | Severity |
| `alert_date` | `DATETIME` | `NOT NULL, DEFAULT CURRENT_TIMESTAMP` | Detection timestamp |
| `investigation_status` | `ENUM('OPEN','UNDER_REVIEW','RESOLVED','DISMISSED')` | `NOT NULL, DEFAULT 'OPEN'` | Review workflow |
| *(Composite)* | | `UNIQUE (transaction_id, alert_reason)` | Prevents duplicate alerts |

### 2.11 `employees`
Stores bank staff credentials and roles for authenticated portal access.
| Column | Type | Constraints | Notes |
|---|---|---|---|
| `employee_id` | `INT` | `PK, AUTO_INCREMENT` | Surrogate key |
| `branch_id` | `INT` | `NULL, FK -> branches(branch_id)` | Assigned branch |
| `full_name` | `VARCHAR(100)` | `NOT NULL` | Employee name |
| `username` | `VARCHAR(50)` | `NOT NULL, UNIQUE` | Login handle |
| `email` | `VARCHAR(120)` | `NOT NULL, UNIQUE` | Corporate email |
| `password_hash` | `VARCHAR(255)` | `NOT NULL` | PBKDF2-HMAC-SHA256 hash |
| `role` | `ENUM('ADMIN','MANAGER','TELLER','ANALYST')` | `NOT NULL, DEFAULT 'TELLER'` | RBAC role |
| `is_active` | `TINYINT(1)` | `NOT NULL, DEFAULT 1` | Account enabled flag |
| `created_at` | `DATETIME` | `NOT NULL, DEFAULT CURRENT_TIMESTAMP` | Created timestamp |

---

## 3. Relationships & Cardinality

1. **`customers` 1 : N `accounts`** — One customer can hold multiple accounts (e.g., Savings + Fixed Deposit); every account belongs to exactly one customer.
2. **`branches` 1 : N `accounts`** — One branch manages many accounts; every account is domiciled at one branch.
3. **`account_types` 1 : N `accounts`** — One product definition governs many accounts.
4. **`accounts` 1 : N `transactions`** — One account generates many ledger entries over time.
5. **`transaction_types` 1 : N `transactions`** — Categorizes each transaction (`DEPOSIT`, `WITHDRAWAL`, `TRANSFER_OUT`, `TRANSFER_IN`).
6. **`customers` 1 : N `beneficiaries`** — A customer can save multiple external beneficiaries.
7. **`customers` 1 : N `loans`** — A customer can hold multiple loans across time or categories.
8. **`branches` 1 : N `loans`** — Each loan is issued by one branch.
9. **`loans` 1 : N `loan_payments`** — A loan is repaid across multiple installment records.
10. **`transactions` 1 : N `suspicious_activities`** and **`customers` 1 : N `suspicious_activities`** — A flagged transaction can raise an alert linked directly to both the transaction and customer for rapid analyst triage.
11. **`branches` 1 : N `employees`** — Staff belong to a branch (nullable for HQ admins).

---

## 4. Why These Tables Are Separated (Normalization Rationale)

- **1NF (Atomic Values & Primary Keys):** Every column holds a single atomic value (e.g., `first_name` and `last_name` are separated; no comma-separated lists of accounts or phone numbers).
- **2NF (No Partial Dependencies):** Every table uses a single-column surrogate primary key (`customer_id`, `account_id`, etc.), so all non-key attributes depend on the full primary key.
- **3NF (No Transitive Dependencies):**
  - `account_types` extracts `minimum_balance` and `interest_rate` out of `accounts` so changing a Savings interest rate requires updating one row instead of hundreds of accounts.
  - `branches` extracts `branch_name`, `branch_code`, `city`, and `address` out of `accounts`, `loans`, and `employees`.
  - `transaction_types` avoids repeating transaction category labels and enforces referential integrity.
  - `loan_payments` is separated from `loans`, and **outstanding balance is computed via SQL** (`total_payable - SUM(payment_amount)`) rather than stored as a redundant column that could drift out of sync.
  - `suspicious_activities` separates compliance workflow state (`investigation_status`, `risk_level`) from immutable ledger rows in `transactions`.

---

## 5. Planned Indexing Strategy

| Index | Table(s) | Column(s) | Purpose |
|---|---|---|---|
| `idx_customers_email` | `customers` | `(email)` *(via UNIQUE)* | Fast O(log N) login/search lookup by email |
| `idx_customers_name` | `customers` | `(last_name, first_name)` | Prefix search & sorting on customer directory |
| `idx_accounts_number` | `accounts` | `(account_number)` *(via UNIQUE)* | Instant account lookup on teller/transfer screens |
| `idx_accounts_customer_status` | `accounts` | `(customer_id, account_status)` | Customer portfolio & active account filtering |
| `idx_transactions_account_date` | `transactions` | `(account_id, transaction_date)` | Composite covering index for account statements & burst-detection window queries |
| `idx_transactions_date` | `transactions` | `(transaction_date)` | Monthly analytics & date-range filtering |
| `idx_loans_customer_status` | `loans` | `(customer_id, loan_status)` | Customer loan portfolio & active loan filters |
| `idx_loan_payments_loan_date` | `loan_payments` | `(loan_id, payment_date)` | Fast repayment aggregation per loan |
| `idx_suspicious_status_risk` | `suspicious_activities` | `(investigation_status, risk_level, alert_date)` | Dashboard pending-alert counts & triage queue |
