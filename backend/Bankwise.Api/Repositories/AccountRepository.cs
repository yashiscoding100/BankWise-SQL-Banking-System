using System.Data;
using Bankwise.Api.Data;
using Bankwise.Api.DTOs;
using Bankwise.Api.Models;
using Bankwise.Api.Services;
using Dapper;
using MySqlConnector;

namespace Bankwise.Api.Repositories;

public sealed class AccountRepository
{
    private readonly MySqlConnectionFactory _db;

    public AccountRepository(MySqlConnectionFactory db) => _db = db;

    public async Task<(IEnumerable<Branch> Branches, IEnumerable<AccountType> AccountTypes)> GetMetadataAsync()
    {
        const string branchSql = "SELECT branch_id, branch_name, branch_code, city, address FROM branches ORDER BY branch_name;";
        const string typeSql = "SELECT account_type_id, type_name, minimum_balance, interest_rate FROM account_types ORDER BY account_type_id;";

        await using var conn = _db.CreateConnection();
        var branches = await conn.QueryAsync<Branch>(branchSql);
        var types = await conn.QueryAsync<AccountType>(typeSql);
        return (branches, types);
    }

    public async Task<IEnumerable<AccountDetailDto>> SearchAsync(
        string? accountNumber, int? accountTypeId, string? status, int? customerId, int limit = 150)
    {
        const string sql = """
            SELECT
                a.account_id,
                a.customer_id,
                CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                a.branch_id,
                b.branch_name,
                a.account_type_id,
                atp.type_name AS account_type,
                atp.minimum_balance,
                atp.interest_rate,
                a.account_number,
                a.current_balance,
                a.opening_date,
                a.account_status
            FROM accounts a
            INNER JOIN customers c ON a.customer_id = c.customer_id
            INNER JOIN branches b ON a.branch_id = b.branch_id
            INNER JOIN account_types atp ON a.account_type_id = atp.account_type_id
            WHERE (@AccountNumber IS NULL OR a.account_number LIKE @LikeAcct)
              AND (@AccountTypeId IS NULL OR a.account_type_id = @AccountTypeId)
              AND (@Status IS NULL OR a.account_status = @Status)
              AND (@CustomerId IS NULL OR a.customer_id = @CustomerId)
            ORDER BY a.account_id DESC
            LIMIT @Limit;
            """;

        var cleanAcct = string.IsNullOrWhiteSpace(accountNumber) ? null : accountNumber.Trim();
        var cleanStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();

        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync<AccountDetailDto>(sql, new
        {
            AccountNumber = cleanAcct,
            LikeAcct = cleanAcct is null ? null : $"%{cleanAcct}%",
            AccountTypeId = accountTypeId,
            Status = cleanStatus,
            CustomerId = customerId,
            Limit = Math.Clamp(limit, 1, 500)
        });
    }

    public async Task<AccountDetailDto?> GetByIdAsync(int accountId)
    {
        const string sql = """
            SELECT
                a.account_id,
                a.customer_id,
                CONCAT(c.first_name, ' ', c.last_name) AS customer_name,
                a.branch_id,
                b.branch_name,
                a.account_type_id,
                atp.type_name AS account_type,
                atp.minimum_balance,
                atp.interest_rate,
                a.account_number,
                a.current_balance,
                a.opening_date,
                a.account_status
            FROM accounts a
            INNER JOIN customers c ON a.customer_id = c.customer_id
            INNER JOIN branches b ON a.branch_id = b.branch_id
            INNER JOIN account_types atp ON a.account_type_id = atp.account_type_id
            WHERE a.account_id = @AccountId
            LIMIT 1;
            """;

        await using var conn = _db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<AccountDetailDto>(sql, new { AccountId = accountId });
    }

    public async Task<IEnumerable<TransactionItemDto>> GetAccountTransactionsAsync(int accountId, int limit = 100)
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
            WHERE t.account_id = @AccountId
            ORDER BY t.transaction_date DESC, t.transaction_id DESC
            LIMIT @Limit;
            """;

        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync<TransactionItemDto>(sql, new { AccountId = accountId, Limit = Math.Clamp(limit, 1, 500) });
    }

    public async Task<int> CreateAsync(CreateAccountDto dto)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        try
        {
            var customerExists = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM customers WHERE customer_id = @CustomerId AND customer_status = 'ACTIVE';",
                new { dto.CustomerId }, tx);
            if (customerExists == 0)
                throw new BusinessRuleException("Customer not found or not ACTIVE.", 404);

            var branchExists = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM branches WHERE branch_id = @BranchId;",
                new { dto.BranchId }, tx);
            if (branchExists == 0)
                throw new BusinessRuleException("Selected branch does not exist.", 404);

            var accountType = await conn.QuerySingleOrDefaultAsync<AccountType>(
                "SELECT account_type_id, type_name, minimum_balance, interest_rate FROM account_types WHERE account_type_id = @AccountTypeId;",
                new { dto.AccountTypeId }, tx);
            if (accountType is null)
                throw new BusinessRuleException("Selected account type does not exist.", 404);

            if (dto.InitialDeposit < accountType.MinimumBalance)
                throw new BusinessRuleException(
                    $"Initial deposit must be at least {accountType.MinimumBalance:N2} for {accountType.TypeName} accounts.");

            var acctNumber = string.IsNullOrWhiteSpace(dto.AccountNumber)
                ? await GenerateNextAccountNumberAsync(conn, tx)
                : dto.AccountNumber.Trim().ToUpperInvariant();

            const string insertAcctSql = """
                INSERT INTO accounts (customer_id, branch_id, account_type_id, account_number, current_balance, opening_date, account_status)
                VALUES (@CustomerId, @BranchId, @AccountTypeId, @AccountNumber, @InitialDeposit, CURDATE(), 'ACTIVE');
                SELECT LAST_INSERT_ID();
                """;

            var newAccountId = await conn.ExecuteScalarAsync<int>(insertAcctSql, new
            {
                dto.CustomerId,
                dto.BranchId,
                dto.AccountTypeId,
                AccountNumber = acctNumber,
                dto.InitialDeposit
            }, tx);

            if (dto.InitialDeposit > 0)
            {
                const string insertTxnSql = """
                    INSERT INTO transactions (account_id, transaction_type_id, amount, transaction_date, reference_number, description, transaction_status)
                    SELECT @AccountId, transaction_type_id, @Amount, NOW(), @RefNumber, 'Account opening initial deposit', 'COMPLETED'
                    FROM transaction_types
                    WHERE type_name = 'DEPOSIT';
                    """;

                await conn.ExecuteAsync(insertTxnSql, new
                {
                    AccountId = newAccountId,
                    Amount = dto.InitialDeposit,
                    RefNumber = $"OPEN{DateTime.UtcNow:yyyyMMddHHmmss}{newAccountId}"
                }, tx);
            }

            await tx.CommitAsync();
            return newAccountId;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            await tx.RollbackAsync();
            throw new BusinessRuleException("Account number already exists. Duplicates are not allowed.", 409);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> UpdateStatusAsync(int accountId, string newStatus)
    {
        var normalized = (newStatus ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized is not ("ACTIVE" or "FROZEN" or "CLOSED"))
            throw new BusinessRuleException("Invalid account status. Allowed: ACTIVE, FROZEN, CLOSED.");

        const string sql = "UPDATE accounts SET account_status = @Status WHERE account_id = @AccountId;";
        await using var conn = _db.CreateConnection();
        var affected = await conn.ExecuteAsync(sql, new { AccountId = accountId, Status = normalized });
        return affected > 0;
    }

    private static async Task<string> GenerateNextAccountNumberAsync(MySqlConnection conn, MySqlTransaction tx)
    {
        var maxId = await conn.ExecuteScalarAsync<int>("SELECT COALESCE(MAX(account_id), 0) + 1 FROM accounts;", transaction: tx);
        return $"BW{1000000000 + maxId}";
    }
}
