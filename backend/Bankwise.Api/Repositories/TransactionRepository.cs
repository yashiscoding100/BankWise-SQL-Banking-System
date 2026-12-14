using System.Data;
using Bankwise.Api.Data;
using Bankwise.Api.DTOs;
using Bankwise.Api.Services;
using Dapper;
using MySqlConnector;

namespace Bankwise.Api.Repositories;

public sealed class TransactionRepository
{
    private readonly MySqlConnectionFactory _db;
    private readonly decimal _highValueThreshold;
    private readonly int _burstMinutes;
    private readonly int _dailyWithdrawalLimit;

    public TransactionRepository(MySqlConnectionFactory db, IConfiguration configuration)
    {
        _db = db;
        _highValueThreshold = configuration.GetValue("MonitoringRules:HighValueThreshold", 100000.00m);
        _burstMinutes = configuration.GetValue("MonitoringRules:BurstWindowMinutes", 15);
        _dailyWithdrawalLimit = configuration.GetValue("MonitoringRules:DailyWithdrawalLimitCount", 3);
    }

    public async Task<IEnumerable<TransactionItemDto>> SearchAsync(
        string? search, string? type, string? status, DateTime? startDate, DateTime? endDate, int limit = 200)
    {
        const string sql = """
            SELECT
                t.transaction_id,
                t.account_id,
                a.account_number,
                CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                b.branch_name,
                tt.type_name AS transaction_type,
                t.amount,
                t.transaction_date,
                t.reference_number,
                t.description,
                t.transaction_status
            FROM transactions t
            INNER JOIN accounts a ON t.account_id = a.account_id
            INNER JOIN customers c ON a.customer_id = c.customer_id
            INNER JOIN branches b ON a.branch_id = b.branch_id
            INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
            WHERE (@Type IS NULL OR tt.type_name = @Type)
              AND (@Status IS NULL OR t.transaction_status = @Status)
              AND (@StartDate IS NULL OR DATE(t.transaction_date) >= @StartDate)
              AND (@EndDate IS NULL OR DATE(t.transaction_date) <= @EndDate)
              AND (
                    @Search IS NULL
                    OR a.account_number LIKE @LikeSearch
                    OR t.reference_number LIKE @LikeSearch
                    OR CONCAT(c.first_name, ' ', c.last_name) LIKE @LikeSearch
                  )
            ORDER BY t.transaction_date DESC, t.transaction_id DESC
            LIMIT @Limit;
            """;

        var cleanSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var cleanType = string.IsNullOrWhiteSpace(type) ? null : type.Trim().ToUpperInvariant();
        var cleanStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();

        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync<TransactionItemDto>(sql, new
        {
            Type = cleanType,
            Status = cleanStatus,
            StartDate = startDate?.Date,
            EndDate = endDate?.Date,
            Search = cleanSearch,
            LikeSearch = cleanSearch is null ? null : $"%{cleanSearch}%",
            Limit = Math.Clamp(limit, 1, 500)
        });
    }

    public async Task<TransactionExecutionResultDto> DepositAsync(DepositWithdrawDto dto)
    {
        if (dto.Amount <= 0)
            throw new BusinessRuleException("Deposit amount must be greater than zero.");

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        try
        {
            var acct = await LockAccountAsync(conn, tx, dto.AccountId);
            EnsureAccountActive(acct, "Account");

            const string creditSql = """
                UPDATE accounts
                SET current_balance = current_balance + @Amount
                WHERE account_id = @AccountId;
                """;
            await conn.ExecuteAsync(creditSql, new { dto.AccountId, dto.Amount }, tx);

            var refNum = GenerateRef("DEP");
            var txnId = await InsertTransactionRowAsync(
                conn, tx, dto.AccountId, "DEPOSIT", dto.Amount, refNum,
                string.IsNullOrWhiteSpace(dto.Description) ? "Branch cash deposit" : dto.Description.Trim());

            var alertCreated = await EvaluateMonitoringRulesAsync(conn, tx, txnId, acct.AccountId, acct.CustomerId, "DEPOSIT", dto.Amount);
            var updatedBalance = acct.CurrentBalance + dto.Amount;

            await tx.CommitAsync();
            return new TransactionExecutionResultDto
            {
                ReferenceNumber = refNum,
                SourceNewBalance = updatedBalance,
                SuspiciousAlertGenerated = alertCreated,
                Message = "Deposit completed successfully."
            };
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<TransactionExecutionResultDto> WithdrawAsync(DepositWithdrawDto dto)
    {
        if (dto.Amount <= 0)
            throw new BusinessRuleException("Withdrawal amount must be greater than zero.");

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        try
        {
            var acct = await LockAccountAsync(conn, tx, dto.AccountId);
            EnsureAccountActive(acct, "Account");

            if (acct.CurrentBalance < dto.Amount)
                throw new BusinessRuleException(
                    $"Insufficient balance. Available: {acct.CurrentBalance:N2}, Requested: {dto.Amount:N2}.", 409);

            const string debitSql = """
                UPDATE accounts
                SET current_balance = current_balance - @Amount
                WHERE account_id = @AccountId;
                """;
            await conn.ExecuteAsync(debitSql, new { dto.AccountId, dto.Amount }, tx);

            var refNum = GenerateRef("WDR");
            var txnId = await InsertTransactionRowAsync(
                conn, tx, dto.AccountId, "WITHDRAWAL", dto.Amount, refNum,
                string.IsNullOrWhiteSpace(dto.Description) ? "Branch cash withdrawal" : dto.Description.Trim());

            var alertCreated = await EvaluateMonitoringRulesAsync(conn, tx, txnId, acct.AccountId, acct.CustomerId, "WITHDRAWAL", dto.Amount);
            var updatedBalance = acct.CurrentBalance - dto.Amount;

            await tx.CommitAsync();
            return new TransactionExecutionResultDto
            {
                ReferenceNumber = refNum,
                SourceNewBalance = updatedBalance,
                SuspiciousAlertGenerated = alertCreated,
                Message = "Withdrawal completed successfully."
            };
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// Executes an atomic fund transfer inside a single ACID MySQL transaction:
    /// 1. Begin transaction
    /// 2. Lock & validate both accounts (sorted order prevents deadlocks)
    /// 3. Check sender balance
    /// 4. Debit sender, credit receiver
    /// 5. Insert TRANSFER_OUT and TRANSFER_IN ledger rows
    /// 6. Evaluate monitoring rules
    /// 7. Commit (or Rollback on any failure)
    /// </summary>
    public async Task<TransactionExecutionResultDto> TransferAsync(TransferRequestDto dto)
    {
        if (dto.Amount <= 0)
            throw new BusinessRuleException("Transfer amount must be greater than zero.");
        if (dto.SourceAccountId == dto.DestinationAccountId)
            throw new BusinessRuleException("Source and destination accounts cannot be the same.");

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        try
        {
            // Lock in deterministic ascending account_id order to eliminate deadlock cycles.
            var firstId = Math.Min(dto.SourceAccountId, dto.DestinationAccountId);
            var secondId = Math.Max(dto.SourceAccountId, dto.DestinationAccountId);

            var firstAcct = await LockAccountAsync(conn, tx, firstId);
            var secondAcct = await LockAccountAsync(conn, tx, secondId);

            var source = dto.SourceAccountId == firstId ? firstAcct : secondAcct;
            var destination = dto.DestinationAccountId == firstId ? firstAcct : secondAcct;

            EnsureAccountActive(source, "Source account");
            EnsureAccountActive(destination, "Destination account");

            if (source.CurrentBalance < dto.Amount)
                throw new BusinessRuleException(
                    $"Insufficient funds in source account {source.AccountNumber}. Available: {source.CurrentBalance:N2}.", 409);

            await conn.ExecuteAsync(
                "UPDATE accounts SET current_balance = current_balance - @Amount WHERE account_id = @AccountId;",
                new { AccountId = source.AccountId, dto.Amount }, tx);

            await conn.ExecuteAsync(
                "UPDATE accounts SET current_balance = current_balance + @Amount WHERE account_id = @AccountId;",
                new { AccountId = destination.AccountId, dto.Amount }, tx);

            var baseRef = GenerateRef("TRF");
            var note = string.IsNullOrWhiteSpace(dto.Description) ? "Internal fund transfer" : dto.Description.Trim();

            var debitTxnId = await InsertTransactionRowAsync(
                conn, tx, source.AccountId, "TRANSFER_OUT", dto.Amount, $"{baseRef}-DR",
                $"{note} (To {destination.AccountNumber})");

            await InsertTransactionRowAsync(
                conn, tx, destination.AccountId, "TRANSFER_IN", dto.Amount, $"{baseRef}-CR",
                $"{note} (From {source.AccountNumber})");

            var alertCreated = await EvaluateMonitoringRulesAsync(
                conn, tx, debitTxnId, source.AccountId, source.CustomerId, "TRANSFER_OUT", dto.Amount);

            await tx.CommitAsync();
            return new TransactionExecutionResultDto
            {
                ReferenceNumber = baseRef,
                SourceNewBalance = source.CurrentBalance - dto.Amount,
                DestinationNewBalance = destination.CurrentBalance + dto.Amount,
                SuspiciousAlertGenerated = alertCreated,
                Message = $"Transfer {baseRef} committed successfully."
            };
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private sealed class LockedAccountRow
    {
        public int AccountId { get; set; }
        public int CustomerId { get; set; }
        public string AccountNumber { get; set; } = string.Empty;
        public decimal CurrentBalance { get; set; }
        public string AccountStatus { get; set; } = string.Empty;
    }

    private static async Task<LockedAccountRow> LockAccountAsync(
        MySqlConnection conn, MySqlTransaction tx, int accountId)
    {
        const string sql = """
            SELECT account_id, customer_id, account_number, current_balance, account_status
            FROM accounts
            WHERE account_id = @AccountId
            FOR UPDATE;
            """;

        var row = await conn.QuerySingleOrDefaultAsync<LockedAccountRow>(sql, new { AccountId = accountId }, tx);
        return row ?? throw new BusinessRuleException($"Account ID {accountId} does not exist.", 404);
    }

    private static void EnsureAccountActive(LockedAccountRow acct, string label)
    {
        if (!string.Equals(acct.AccountStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException($"{label} ({acct.AccountNumber}) is {acct.AccountStatus}, not ACTIVE.", 409);
    }

    private static async Task<long> InsertTransactionRowAsync(
        MySqlConnection conn, MySqlTransaction tx, int accountId, string typeName,
        decimal amount, string refNumber, string description)
    {
        const string sql = """
            INSERT INTO transactions (account_id, transaction_type_id, amount, transaction_date, reference_number, description, transaction_status)
            SELECT @AccountId, transaction_type_id, @Amount, NOW(), @ReferenceNumber, @Description, 'COMPLETED'
            FROM transaction_types
            WHERE type_name = @TypeName;
            SELECT LAST_INSERT_ID();
            """;

        return await conn.ExecuteScalarAsync<long>(sql, new
        {
            AccountId = accountId,
            TypeName = typeName,
            Amount = amount,
            ReferenceNumber = refNumber,
            Description = description
        }, tx);
    }

    private async Task<bool> EvaluateMonitoringRulesAsync(
        MySqlConnection conn, MySqlTransaction tx, long txnId, int accountId,
        int customerId, string typeName, decimal amount)
    {
        var triggered = false;

        // Rule 1: High-value threshold
        if (amount >= _highValueThreshold)
        {
            var risk = amount >= (_highValueThreshold * 2.5m) ? "HIGH" : "MEDIUM";
            await InsertAlertAsync(conn, tx, txnId, customerId,
                $"High-value transaction >= {_highValueThreshold:N0}", risk);
            triggered = true;
        }

        // Rule 2: Rapid burst within configurable window
        const string burstSql = """
            SELECT COUNT(*)
            FROM transactions
            WHERE account_id = @AccountId
              AND transaction_id <> @TxnId
              AND transaction_status = 'COMPLETED'
              AND transaction_date >= DATE_SUB(NOW(), INTERVAL @BurstMinutes MINUTE);
            """;
        var recentCount = await conn.ExecuteScalarAsync<int>(burstSql, new { AccountId = accountId, TxnId = txnId, BurstMinutes = _burstMinutes }, tx);
        if (recentCount >= 1)
        {
            await InsertAlertAsync(conn, tx, txnId, customerId,
                $"Multiple rapid transactions within {_burstMinutes} minutes", "MEDIUM");
            triggered = true;
        }

        // Rule 3: Frequent same-day withdrawals
        if (typeName == "WITHDRAWAL")
        {
            const string wdrSql = """
                SELECT COUNT(*)
                FROM transactions t
                INNER JOIN transaction_types tt ON t.transaction_type_id = tt.transaction_type_id
                WHERE t.account_id = @AccountId
                  AND tt.type_name = 'WITHDRAWAL'
                  AND t.transaction_status = 'COMPLETED'
                  AND DATE(t.transaction_date) = CURDATE();
                """;
            var dailyWdr = await conn.ExecuteScalarAsync<int>(wdrSql, new { AccountId = accountId }, tx);
            if (dailyWdr >= _dailyWithdrawalLimit)
            {
                await InsertAlertAsync(conn, tx, txnId, customerId,
                    "Unusually frequent withdrawals on same day", "HIGH");
                triggered = true;
            }
        }

        return triggered;
    }

    private static async Task InsertAlertAsync(
        MySqlConnection conn, MySqlTransaction tx, long txnId, int customerId, string reason, string riskLevel)
    {
        const string sql = """
            INSERT IGNORE INTO suspicious_activities
                (transaction_id, customer_id, alert_reason, risk_level, alert_date, investigation_status)
            VALUES
                (@TxnId, @CustomerId, @Reason, @RiskLevel, NOW(), 'OPEN');
            """;

        await conn.ExecuteAsync(sql, new { TxnId = txnId, CustomerId = customerId, Reason = reason, RiskLevel = riskLevel }, tx);
    }

    private static string GenerateRef(string prefix)
        => $"{prefix}{DateTime.UtcNow:yyyyMMddHHmmssfff}{Random.Shared.Next(10, 99)}";
}
