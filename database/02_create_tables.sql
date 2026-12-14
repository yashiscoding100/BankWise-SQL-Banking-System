-- ============================================================================
-- BANKWISE: Banking Operations and SQL Analytics System
-- Script 02: Create Normalized Tables (3NF)
-- ============================================================================

USE bankwise_db;

-- 1. Bank branches
CREATE TABLE branches (
    branch_id    INT AUTO_INCREMENT PRIMARY KEY,
    branch_name  VARCHAR(100) NOT NULL,
    branch_code  VARCHAR(20)  NOT NULL,
    city         VARCHAR(60)  NOT NULL,
    address      VARCHAR(255) NOT NULL
) ENGINE=InnoDB;

-- 2. Account product types (eliminates repeating minimum balance & rate in accounts)
CREATE TABLE account_types (
    account_type_id  INT AUTO_INCREMENT PRIMARY KEY,
    type_name        VARCHAR(50)   NOT NULL,
    minimum_balance  DECIMAL(15,2) NOT NULL,
    interest_rate    DECIMAL(5,2)  NOT NULL,
    CONSTRAINT chk_account_types_min_bal CHECK (minimum_balance >= 0.00),
    CONSTRAINT chk_account_types_rate    CHECK (interest_rate >= 0.00)
) ENGINE=InnoDB;

-- 3. Customers
CREATE TABLE customers (
    customer_id      INT AUTO_INCREMENT PRIMARY KEY,
    first_name       VARCHAR(50)  NOT NULL,
    last_name        VARCHAR(50)  NOT NULL,
    email            VARCHAR(120) NOT NULL,
    phone            VARCHAR(20)  NOT NULL,
    date_of_birth    DATE         NOT NULL,
    address          VARCHAR(255) NOT NULL,
    city             VARCHAR(60)  NOT NULL,
    created_at       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    customer_status  ENUM('ACTIVE', 'INACTIVE', 'SUSPENDED') NOT NULL DEFAULT 'ACTIVE'
) ENGINE=InnoDB;

-- 4. Bank accounts
CREATE TABLE accounts (
    account_id       INT AUTO_INCREMENT PRIMARY KEY,
    customer_id      INT           NOT NULL,
    branch_id        INT           NOT NULL,
    account_type_id  INT           NOT NULL,
    account_number   VARCHAR(20)   NOT NULL,
    current_balance  DECIMAL(15,2) NOT NULL DEFAULT 0.00,
    opening_date     DATE          NOT NULL,
    account_status   ENUM('ACTIVE', 'FROZEN', 'CLOSED') NOT NULL DEFAULT 'ACTIVE',
    CONSTRAINT chk_accounts_balance CHECK (current_balance >= 0.00)
) ENGINE=InnoDB;

-- 5. Transaction types lookup table
CREATE TABLE transaction_types (
    transaction_type_id  INT AUTO_INCREMENT PRIMARY KEY,
    type_name            VARCHAR(30) NOT NULL
) ENGINE=InnoDB;

-- 6. Immutable financial transactions ledger
CREATE TABLE transactions (
    transaction_id       BIGINT AUTO_INCREMENT PRIMARY KEY,
    account_id           INT           NOT NULL,
    transaction_type_id  INT           NOT NULL,
    amount               DECIMAL(15,2) NOT NULL,
    transaction_date     DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    reference_number     VARCHAR(40)   NOT NULL,
    description          VARCHAR(255)  NULL,
    transaction_status   ENUM('COMPLETED', 'PENDING', 'FAILED', 'REVERSED') NOT NULL DEFAULT 'COMPLETED',
    CONSTRAINT chk_transactions_amount CHECK (amount > 0.00)
) ENGINE=InnoDB;

-- 7. Saved transfer beneficiaries per customer
CREATE TABLE beneficiaries (
    beneficiary_id              INT AUTO_INCREMENT PRIMARY KEY,
    customer_id                 INT          NOT NULL,
    beneficiary_name            VARCHAR(100) NOT NULL,
    beneficiary_account_number  VARCHAR(20)  NOT NULL,
    bank_name                   VARCHAR(100) NOT NULL,
    created_at                  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB;

-- 8. Customer loans
CREATE TABLE loans (
    loan_id           INT AUTO_INCREMENT PRIMARY KEY,
    customer_id       INT           NOT NULL,
    branch_id         INT           NOT NULL,
    loan_type         ENUM('HOME', 'PERSONAL', 'EDUCATION', 'AUTO', 'BUSINESS') NOT NULL,
    principal_amount  DECIMAL(15,2) NOT NULL,
    interest_rate     DECIMAL(5,2)  NOT NULL,
    tenure_months     INT           NOT NULL,
    loan_start_date   DATE          NOT NULL,
    loan_status       ENUM('ACTIVE', 'CLOSED', 'DEFAULTED', 'PENDING') NOT NULL DEFAULT 'ACTIVE',
    CONSTRAINT chk_loans_principal CHECK (principal_amount > 0.00),
    CONSTRAINT chk_loans_rate      CHECK (interest_rate >= 0.00),
    CONSTRAINT chk_loans_tenure    CHECK (tenure_months > 0)
) ENGINE=InnoDB;

-- 9. Loan repayment installments
CREATE TABLE loan_payments (
    payment_id      INT AUTO_INCREMENT PRIMARY KEY,
    loan_id         INT           NOT NULL,
    payment_amount  DECIMAL(15,2) NOT NULL,
    payment_date    DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    payment_status  ENUM('COMPLETED', 'PENDING', 'FAILED') NOT NULL DEFAULT 'COMPLETED',
    CONSTRAINT chk_loan_payments_amount CHECK (payment_amount > 0.00)
) ENGINE=InnoDB;

-- 10. Simulated suspicious activity monitoring alerts
CREATE TABLE suspicious_activities (
    alert_id              INT AUTO_INCREMENT PRIMARY KEY,
    transaction_id        BIGINT       NOT NULL,
    customer_id           INT          NOT NULL,
    alert_reason          VARCHAR(255) NOT NULL,
    risk_level            ENUM('LOW', 'MEDIUM', 'HIGH') NOT NULL,
    alert_date            DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    investigation_status  ENUM('OPEN', 'UNDER_REVIEW', 'RESOLVED', 'DISMISSED') NOT NULL DEFAULT 'OPEN'
) ENGINE=InnoDB;

-- 11. Bank employees (portal authentication and RBAC)
CREATE TABLE employees (
    employee_id    INT AUTO_INCREMENT PRIMARY KEY,
    branch_id      INT          NULL,
    full_name      VARCHAR(100) NOT NULL,
    username       VARCHAR(50)  NOT NULL,
    email          VARCHAR(120) NOT NULL,
    password_hash  VARCHAR(255) NOT NULL,
    role           ENUM('ADMIN', 'MANAGER', 'TELLER', 'ANALYST') NOT NULL DEFAULT 'TELLER',
    is_active      TINYINT(1)   NOT NULL DEFAULT 1,
    created_at     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB;
