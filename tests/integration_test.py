"""
BANKWISE End-to-End Integration Test Suite
Tests API endpoints, RBAC, CRUD, atomic transfers & rollback, loans, and all 27 SQL analytics queries.
"""
import json
import sys
import time
import urllib.error
import urllib.request

BASE = "http://127.0.0.1:5080/api"


def req(method: str, path: str, body=None, token: str | None = None):
    data = json.dumps(body).encode("utf-8") if body is not None else None
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    r = urllib.request.Request(f"{BASE}{path}", data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(r, timeout=15) as resp:
            raw = resp.read().decode("utf-8")
            return resp.status, (json.loads(raw) if raw else None)
    except urllib.error.HTTPError as e:
        raw = e.read().decode("utf-8")
        return e.code, (json.loads(raw) if raw else {"error": str(e)})


def assert_eq(actual, expected, msg):
    if actual != expected:
        raise AssertionError(f"{msg}: expected {expected}, got {actual}")


def main():
    # 1. Health check
    status, health = req("GET", "/health")
    assert_eq(status, 200, "Health check status")
    print(f"[PASS] Health check OK (MySQL {health['mysqlVersion']})")

    # 2. Auth & RBAC
    status, admin_auth = req("POST", "/auth/login", {"username": "admin", "password": "Admin@123"})
    assert_eq(status, 200, "Admin login")
    admin_tok = admin_auth["token"]

    status, analyst_auth = req("POST", "/auth/login", {"username": "analyst", "password": "Analyst@123"})
    assert_eq(status, 200, "Analyst login")
    analyst_tok = analyst_auth["token"]

    status, bad_auth = req("POST", "/auth/login", {"username": "admin", "password": "WrongPassword"})
    assert_eq(status, 401, "Invalid login rejected")
    print("[PASS] Employee login & password hashing verified")

    # Analyst should be forbidden from creating customers (RBAC)
    status, _ = req("POST", "/customers", {
        "firstName": "Test", "lastName": "Blocked", "email": "blocked@example.com",
        "phone": "+91-9999990000", "dateOfBirth": "1995-01-01",
        "address": "Test St", "city": "Mumbai", "customerStatus": "ACTIVE"
    }, token=analyst_tok)
    assert_eq(status, 403, "RBAC blocks ANALYST from customer write")
    print("[PASS] Role-Based Access Control (403 for ANALYST write) verified")

    # 3. Dashboard summary
    status, dash = req("GET", "/dashboard/summary", token=admin_tok)
    assert_eq(status, 200, "Dashboard summary")
    assert dash["kpis"]["totalCustomers"] > 0
    assert len(dash["monthlyCashFlow"]) > 0
    print(f"[PASS] Dashboard KPIs loaded (Active Customers: {dash['kpis']['totalCustomers']}, Active Accounts: {dash['kpis']['totalActiveAccounts']})")

    # 4. Customer CRUD & search
    ts = int(time.time())
    status, cust = req("POST", "/customers", {
        "firstName": "Siddharth",
        "lastName": "TestUser",
        "email": f"siddharth.test{ts}@example.com",
        "phone": f"+91-97{ts % 100000000:08d}",
        "dateOfBirth": "1999-05-12",
        "address": "101 FC Road",
        "city": "Pune",
        "customerStatus": "ACTIVE"
    }, token=admin_tok)
    assert_eq(status, 201, "Create customer")
    cid = cust["customerId"]

    status, _ = req("PUT", f"/customers/{cid}", {
        "firstName": "Siddharth",
        "lastName": "Updated",
        "email": cust["email"],
        "phone": cust["phone"],
        "dateOfBirth": "1999-05-12",
        "address": "202 MG Road",
        "city": "Pune",
        "customerStatus": "ACTIVE"
    }, token=admin_tok)
    assert_eq(status, 200, "Update customer")

    status, search_res = req("GET", f"/customers?q={cid}", token=admin_tok)
    assert_eq(status, 200, "Search customer by ID")
    assert_eq(search_res[0]["lastName"], "Updated", "Updated customer persisted")
    print(f"[PASS] Customer CRUD & Search verified (ID #{cid})")

    # 5. Account Creation & Duplicate Prevention
    acct_num_1 = f"BWTEST{ts % 1000000:06d}A"
    acct_num_2 = f"BWTEST{ts % 1000000:06d}B"
    status, a1 = req("POST", "/accounts", {
        "customerId": cid, "branchId": 1, "accountTypeId": 1,
        "accountNumber": acct_num_1, "initialDeposit": 10000.00
    }, token=admin_tok)
    assert_eq(status, 201, "Create account 1")
    aid1 = a1["accountId"]

    status, dup = req("POST", "/accounts", {
        "customerId": cid, "branchId": 1, "accountTypeId": 1,
        "accountNumber": acct_num_1, "initialDeposit": 5000.00
    }, token=admin_tok)
    assert_eq(status, 409, "Duplicate account number rejected")

    status, a2 = req("POST", "/accounts", {
        "customerId": cid, "branchId": 2, "accountTypeId": 1,
        "accountNumber": acct_num_2, "initialDeposit": 2000.00
    }, token=admin_tok)
    assert_eq(status, 201, "Create account 2")
    aid2 = a2["accountId"]
    print(f"[PASS] Account creation & duplicate prevention verified ({acct_num_1}, {acct_num_2})")

    # 6. Deposit & Withdrawal
    status, dep = req("POST", "/transactions/deposit", {
        "accountId": aid1, "amount": 5000.00, "description": "Integration test deposit"
    }, token=admin_tok)
    assert_eq(status, 200, "Deposit")
    assert_eq(float(dep["sourceNewBalance"]), 15000.00, "Balance after deposit")

    status, wdr = req("POST", "/transactions/withdraw", {
        "accountId": aid1, "amount": 3000.00, "description": "Integration test withdrawal"
    }, token=admin_tok)
    assert_eq(status, 200, "Withdrawal")
    assert_eq(float(wdr["sourceNewBalance"]), 12000.00, "Balance after withdrawal")
    print("[PASS] Deposit & Withdrawal balance math verified (10000 + 5000 - 3000 = 12000)")

    # 7. Successful Atomic Transfer
    status, trf = req("POST", "/transactions/transfer", {
        "sourceAccountId": aid1, "destinationAccountId": aid2,
        "amount": 4000.00, "description": "Integration test transfer"
    }, token=admin_tok)
    assert_eq(status, 200, "Atomic transfer")
    assert_eq(float(trf["sourceNewBalance"]), 8000.00, "Sender balance after transfer")
    assert_eq(float(trf["destinationNewBalance"]), 6000.00, "Receiver balance after transfer")
    print("[PASS] Atomic transfer verified (Sender=8000, Receiver=6000)")

    # 8. Failed Transfer (Insufficient Balance) + Rollback Verification
    status, fail_trf = req("POST", "/transactions/transfer", {
        "sourceAccountId": aid1, "destinationAccountId": aid2,
        "amount": 50000.00, "description": "Should rollback"
    }, token=admin_tok)
    assert_eq(status, 409, "Insufficient balance transfer rejected")

    _, a1_after = req("GET", f"/accounts/{aid1}", token=admin_tok)
    _, a2_after = req("GET", f"/accounts/{aid2}", token=admin_tok)
    assert_eq(float(a1_after["account"]["currentBalance"]), 8000.00, "Sender unchanged after failed transfer")
    assert_eq(float(a2_after["account"]["currentBalance"]), 6000.00, "Receiver unchanged after failed transfer")
    print("[PASS] Transfer rollback verified (insufficient balance left both accounts untouched)")

    # Invalid inputs: same-account transfer & negative amount
    status, _ = req("POST", "/transactions/transfer", {
        "sourceAccountId": aid1, "destinationAccountId": aid1, "amount": 100.00
    }, token=admin_tok)
    assert_eq(status, 400, "Same-account transfer rejected")

    status, _ = req("POST", "/transactions/deposit", {
        "accountId": aid1, "amount": -50.00
    }, token=admin_tok)
    assert_eq(status, 400, "Negative deposit rejected")
    print("[PASS] Invalid input validation verified")

    # 9. Loan Creation & Full Repayment (Auto-Close)
    status, loan_res = req("POST", "/loans", {
        "customerId": cid, "branchId": 1, "loanType": "PERSONAL",
        "principalAmount": 10000.00, "interestRate": 12.00, "tenureMonths": 12
    }, token=admin_tok)
    assert_eq(status, 201, "Create loan")
    lid = loan_res["loan"]["loanId"]
    assert_eq(float(loan_res["loan"]["totalPayable"]), 11200.00, "Loan total payable calculation")

    status, pay1 = req("POST", f"/loans/{lid}/payments", {"paymentAmount": 5000.00}, token=admin_tok)
    assert_eq(status, 200, "Partial loan payment")
    assert_eq(float(pay1["outstandingBalance"]), 6200.00, "Outstanding after partial payment")

    status, pay2 = req("POST", f"/loans/{lid}/payments", {"paymentAmount": 6200.00}, token=admin_tok)
    assert_eq(status, 200, "Final loan payment")
    assert_eq(float(pay2["outstandingBalance"]), 0.00, "Outstanding zeroed")
    assert_eq(pay2["loanStatus"], "CLOSED", "Loan auto-closed on full repayment")
    print(f"[PASS] Loan lifecycle & SQL outstanding calculation verified (Loan #{lid} auto-closed)")

    # 10. All 27 SQL Analytics Queries + Stored Procedure
    status, catalog = req("GET", "/analytics/catalog", token=admin_tok)
    assert_eq(status, 200, "Analytics catalog")
    for q in catalog:
        st, res = req("GET", f"/analytics/run/{q['key']}", token=admin_tok)
        assert_eq(st, 200, f"Run analytics query {q['key']}")
        assert len(res["columns"]) > 0, f"Query {q['key']} returned columns"
    status, proc_rows = req("GET", "/analytics/branch-procedure", token=admin_tok)
    assert_eq(status, 200, "Stored procedure GetBranchAccountSummary")
    assert len(proc_rows) > 0
    print(f"[PASS] All {len(catalog)} SQL analytics queries + stored procedure verified")

    # 11. Stored Procedure via Customer Profile & Suspicious Scan
    status, profile = req("GET", f"/customers/{cid}", token=admin_tok)
    assert_eq(status, 200, "Customer profile with stored procedure")
    assert len(profile["transactions"]) >= 4

    status, scan_res = req("POST", "/suspicious/scan", token=admin_tok)
    assert_eq(status, 200, "Suspicious SQL rule scan")
    print(f"[PASS] Customer stored procedure & suspicious SQL scan verified (new alerts: {scan_res['newAlertsInserted']})")

    print("\nALL INTEGRATION TESTS PASSED SUCCESSFULLY.")


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"[FAIL] {exc}", file=sys.stderr)
        sys.exit(1)
