# BANKWISE — Entity Relationship Diagram

## 1. Mermaid ER Diagram (`bankwise_db`)

```mermaid
erDiagram
    BRANCHES {
        int branch_id PK
        varchar branch_name
        varchar branch_code UK
        varchar city
        varchar address
    }

    EMPLOYEES {
        int employee_id PK
        int branch_id FK
        varchar full_name
        varchar username UK
        varchar email UK
        varchar password_hash
        enum role
        tinyint is_active
        datetime created_at
    }

    CUSTOMERS {
        int customer_id PK
        varchar first_name
        varchar last_name
        varchar email UK
        varchar phone UK
        date date_of_birth
        varchar address
        varchar city
        datetime created_at
        enum customer_status
    }

    ACCOUNT_TYPES {
        int account_type_id PK
        varchar type_name UK
        decimal minimum_balance
        decimal interest_rate
    }

    ACCOUNTS {
        int account_id PK
        int customer_id FK
        int branch_id FK
        int account_type_id FK
        varchar account_number UK
        decimal current_balance
        date opening_date
        enum account_status
    }

    TRANSACTION_TYPES {
        int transaction_type_id PK
        varchar type_name UK
    }

    TRANSACTIONS {
        bigint transaction_id PK
        int account_id FK
        int transaction_type_id FK
        decimal amount
        datetime transaction_date
        varchar reference_number UK
        varchar description
        enum transaction_status
    }

    BENEFICIARIES {
        int beneficiary_id PK
        int customer_id FK
        varchar beneficiary_name
        varchar beneficiary_account_number
        varchar bank_name
        datetime created_at
    }

    LOANS {
        int loan_id PK
        int customer_id FK
        int branch_id FK
        enum loan_type
        decimal principal_amount
        decimal interest_rate
        int tenure_months
        date loan_start_date
        enum loan_status
    }

    LOAN_PAYMENTS {
        int payment_id PK
        int loan_id FK
        decimal payment_amount
        datetime payment_date
        enum payment_status
    }

    SUSPICIOUS_ACTIVITIES {
        int alert_id PK
        bigint transaction_id FK
        int customer_id FK
        varchar alert_reason
        enum risk_level
        datetime alert_date
        enum investigation_status
    }

    BRANCHES ||--o{ EMPLOYEES : "employs"
    BRANCHES ||--o{ ACCOUNTS : "manages"
    BRANCHES ||--o{ LOANS : "issues"

    CUSTOMERS ||--o{ ACCOUNTS : "owns"
    CUSTOMERS ||--o{ BENEFICIARIES : "registers"
    CUSTOMERS ||--o{ LOANS : "borrows"
    CUSTOMERS ||--o{ SUSPICIOUS_ACTIVITIES : "flagged_for"

    ACCOUNT_TYPES ||--o{ ACCOUNTS : "defines"
    ACCOUNTS ||--o{ TRANSACTIONS : "records"
    TRANSACTION_TYPES ||--o{ TRANSACTIONS : "categorizes"

    LOANS ||--o{ LOAN_PAYMENTS : "repaid_by"
    TRANSACTIONS ||--o{ SUSPICIOUS_ACTIVITIES : "triggers"
```

## 2. Foreign Key Summary

| Child Table | Foreign Key Column | Parent Table | Delete Rule |
|---|---|---|---|
| `employees` | `branch_id` | `branches(branch_id)` | `SET NULL` |
| `accounts` | `customer_id` | `customers(customer_id)` | `RESTRICT` |
| `accounts` | `branch_id` | `branches(branch_id)` | `RESTRICT` |
| `accounts` | `account_type_id` | `account_types(account_type_id)` | `RESTRICT` |
| `transactions` | `account_id` | `accounts(account_id)` | `RESTRICT` |
| `transactions` | `transaction_type_id` | `transaction_types(transaction_type_id)` | `RESTRICT` |
| `beneficiaries` | `customer_id` | `customers(customer_id)` | `CASCADE` |
| `loans` | `customer_id` | `customers(customer_id)` | `RESTRICT` |
| `loans` | `branch_id` | `branches(branch_id)` | `RESTRICT` |
| `loan_payments` | `loan_id` | `loans(loan_id)` | `RESTRICT` |
| `suspicious_activities` | `transaction_id` | `transactions(transaction_id)` | `RESTRICT` |
| `suspicious_activities` | `customer_id` | `customers(customer_id)` | `RESTRICT` |

> **Why `RESTRICT` on financial tables?** In banking systems, historical accounts, transactions, loans, and audit alerts must never be silently cascade-deleted. Accounts or customers are transitioned to `CLOSED` or `INACTIVE` rather than purged.
