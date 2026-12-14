using Bankwise.Api.Data;
using Bankwise.Api.DTOs;
using Dapper;

namespace Bankwise.Api.Repositories;

public sealed class DashboardRepository
{
    private readonly MySqlConnectionFactory _db;

    public DashboardRepository(MySqlConnectionFactory db) => _db = db;

    public async Task<DashboardSummaryDto> GetSummaryAsync()
    {
        const string kpiSql = """
            SELECT
                (SELECT COUNT(*) FROM customers WHERE customer_status = 'ACTIVE') AS TotalCustomers,
                (SELECT COUNT(*) FROM accounts WHERE account_status = 'ACTIVE') AS TotalActiveAccounts,
                (SELECT COALESCE(SUM(t.amount), 0.00)
                 FROM transactions t
                 INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                 WHERE t.transaction_status = 'COMPLETED' AND tt.type_name = 'DEPOSIT') AS TotalDeposits,
                (SELECT COALESCE(SUM(t.amount), 0.00)
                 FROM transactions t
                 INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                 WHERE t.transaction_status = 'COMPLETED' AND tt.type_name = 'WITHDRAWAL') AS TotalWithdrawals,
                (SELECT COALESCE(SUM(principal_amount), 0.00)
                 FROM loans WHERE loan_status IN ('ACTIVE', 'DEFAULTED')) AS TotalLoanAmount,
                (SELECT COUNT(*) FROM transactions) AS TotalTransactions,
                (SELECT COUNT(*) FROM suspicious_activities
                 WHERE investigation_status IN ('OPEN', 'UNDER_REVIEW')) AS PendingSuspiciousAlerts;
            """;

        // Queries View: monthly_transaction_summary
        const string monthlySql = """
            SELECT
                month_label AS MonthLabel,
                total_deposits AS TotalDeposits,
                total_withdrawals AS TotalWithdrawals,
                total_transactions AS TotalTransactions
            FROM monthly_transaction_summary
            ORDER BY txn_year ASC, txn_month ASC;
            """;

        const string acctTypeSql = """
            SELECT
                atp.type_name AS Label,
                COUNT(a.account_id) AS Count,
                COALESCE(SUM(a.current_balance), 0.00) AS TotalAmount
            FROM account_types atp
            LEFT JOIN accounts a ON atp.account_type_id = a.account_type_id
            GROUP BY atp.account_type_id, atp.type_name
            ORDER BY Count DESC;
            """;

        const string loanTypeSql = """
            SELECT
                loan_type AS Label,
                COUNT(*) AS Count,
                COALESCE(SUM(principal_amount), 0.00) AS TotalAmount
            FROM loans
            GROUP BY loan_type
            ORDER BY TotalAmount DESC;
            """;

        const string recentAlertsSql = """
            SELECT
                sa.alert_id,
                sa.transaction_id,
                sa.customer_id,
                CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                a.account_number,
                t.amount AS transaction_amount,
                tt.type_name AS transaction_type,
                sa.alert_reason,
                sa.risk_level,
                sa.alert_date,
                sa.investigation_status
            FROM suspicious_activities sa
            INNER JOIN customers c ON sa.customer_id = c.customer_id
            INNER JOIN transactions t ON sa.transaction_id = t.transaction_id
            INNER JOIN accounts a ON t.account_id = a.account_id
            INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
            WHERE sa.investigation_status IN ('OPEN', 'UNDER_REVIEW')
            ORDER BY FIELD(sa.risk_level, 'HIGH', 'MEDIUM', 'LOW'), sa.alert_date DESC
            LIMIT 8;
            """;

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        var kpis = await conn.QuerySingleAsync<DashboardKpisDto>(kpiSql);
        var monthly = (await conn.QueryAsync<MonthlyCashFlowDto>(monthlySql)).ToList();
        var acctTypes = (await conn.QueryAsync<CategoryMetricDto>(acctTypeSql)).ToList();
        var loanTypes = (await conn.QueryAsync<CategoryMetricDto>(loanTypeSql)).ToList();
        var alerts = (await conn.QueryAsync<SuspiciousAlertDto>(recentAlertsSql)).ToList();

        return new DashboardSummaryDto
        {
            Kpis = kpis,
            MonthlyCashFlow = monthly,
            AccountsByType = acctTypes,
            LoansByType = loanTypes,
            RecentAlerts = alerts
        };
    }
}
