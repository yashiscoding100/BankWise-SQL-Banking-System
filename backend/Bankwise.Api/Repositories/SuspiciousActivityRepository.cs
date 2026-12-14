using Bankwise.Api.Data;
using Bankwise.Api.DTOs;
using Bankwise.Api.Services;
using Dapper;

namespace Bankwise.Api.Repositories;

public sealed class SuspiciousActivityRepository
{
    private readonly MySqlConnectionFactory _db;
    private readonly decimal _highValueThreshold;
    private readonly int _burstMinutes;
    private readonly int _dailyWithdrawalLimit;

    public SuspiciousActivityRepository(MySqlConnectionFactory db, IConfiguration configuration)
    {
        _db = db;
        _highValueThreshold = configuration.GetValue("MonitoringRules:HighValueThreshold", 100000.00m);
        _burstMinutes = configuration.GetValue("MonitoringRules:BurstWindowMinutes", 15);
        _dailyWithdrawalLimit = configuration.GetValue("MonitoringRules:DailyWithdrawalLimitCount", 3);
    }

    public async Task<IEnumerable<SuspiciousAlertDto>> ListAsync(string? riskLevel, string? status)
    {
        const string sql = """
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
            WHERE (@RiskLevel IS NULL OR sa.risk_level = @RiskLevel)
              AND (@Status IS NULL OR sa.investigation_status = @Status)
            ORDER BY FIELD(sa.investigation_status, 'OPEN', 'UNDER_REVIEW', 'RESOLVED', 'DISMISSED'),
                     FIELD(sa.risk_level, 'HIGH', 'MEDIUM', 'LOW'),
                     sa.alert_date DESC;
            """;

        var cleanRisk = string.IsNullOrWhiteSpace(riskLevel) ? null : riskLevel.Trim().ToUpperInvariant();
        var cleanStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();

        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync<SuspiciousAlertDto>(sql, new { RiskLevel = cleanRisk, Status = cleanStatus });
    }

    /// <summary>
    /// Runs SQL pattern detection queries over transactions and inserts any newly detected
    /// simulated monitoring alerts into suspicious_activities idempotently.
    /// </summary>
    public async Task<int> RunSqlRuleScanAsync()
    {
        var inserted = 0;
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        // Rule 1: High-value transactions
        const string rule1Sql = """
            INSERT IGNORE INTO suspicious_activities
                (transaction_id, customer_id, alert_reason, risk_level, alert_date, investigation_status)
            SELECT
                t.transaction_id,
                a.customer_id,
                'High-value transaction >= 100,000',
                CASE WHEN t.amount >= (@Threshold * 2.5) THEN 'HIGH' ELSE 'MEDIUM' END,
                NOW(),
                'OPEN'
            FROM transactions t
            INNER JOIN accounts a ON t.account_id = a.account_id
            WHERE t.transaction_status = 'COMPLETED'
              AND t.amount >= @Threshold;
            """;
        inserted += await conn.ExecuteAsync(rule1Sql, new { Threshold = _highValueThreshold });

        // Rule 2: Rapid burst transactions within N minutes using LAG() window function
        const string rule2Sql = """
            INSERT IGNORE INTO suspicious_activities
                (transaction_id, customer_id, alert_reason, risk_level, alert_date, investigation_status)
            SELECT
                transaction_id,
                customer_id,
                CONCAT('Multiple rapid transactions within ', @BurstMinutes, ' minutes'),
                'MEDIUM',
                NOW(),
                'OPEN'
            FROM (
                SELECT
                    t.transaction_id,
                    a.customer_id,
                    t.transaction_date,
                    LAG(t.transaction_date) OVER (
                        PARTITION BY t.account_id
                        ORDER BY t.transaction_date ASC, t.transaction_id ASC
                    ) AS prev_dt
                FROM transactions t
                INNER JOIN accounts a ON t.account_id = a.account_id
                WHERE t.transaction_status = 'COMPLETED'
            ) gaps
            WHERE prev_dt IS NOT NULL
              AND TIMESTAMPDIFF(MINUTE, prev_dt, transaction_date) <= @BurstMinutes;
            """;
        inserted += await conn.ExecuteAsync(rule2Sql, new { BurstMinutes = _burstMinutes });

        // Rule 3: Unusually frequent same-day withdrawals
        const string rule3Sql = """
            INSERT IGNORE INTO suspicious_activities
                (transaction_id, customer_id, alert_reason, risk_level, alert_date, investigation_status)
            SELECT
                latest_txn_id,
                customer_id,
                'Unusually frequent withdrawals on same day',
                'HIGH',
                NOW(),
                'OPEN'
            FROM (
                SELECT
                    a.customer_id,
                    MAX(t.transaction_id) AS latest_txn_id,
                    COUNT(*) AS wdr_count
                FROM transactions t
                INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                INNER JOIN accounts a ON t.account_id = a.account_id
                WHERE tt.type_name = 'WITHDRAWAL'
                  AND t.transaction_status = 'COMPLETED'
                GROUP BY a.account_id, a.customer_id, DATE(t.transaction_date)
                HAVING COUNT(*) >= @DailyLimit
            ) freq;
            """;
        inserted += await conn.ExecuteAsync(rule3Sql, new { DailyLimit = _dailyWithdrawalLimit });

        return inserted;
    }

    public async Task<bool> UpdateStatusAsync(int alertId, string status)
    {
        var normalized = (status ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized is not ("OPEN" or "UNDER_REVIEW" or "RESOLVED" or "DISMISSED"))
            throw new BusinessRuleException("Invalid status. Allowed: OPEN, UNDER_REVIEW, RESOLVED, DISMISSED.");

        const string sql = "UPDATE suspicious_activities SET investigation_status = @Status WHERE alert_id = @AlertId;";
        await using var conn = _db.CreateConnection();
        return await conn.ExecuteAsync(sql, new { AlertId = alertId, Status = normalized }) > 0;
    }
}
