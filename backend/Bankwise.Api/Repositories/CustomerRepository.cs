using System.Data;
using Bankwise.Api.Data;
using Bankwise.Api.DTOs;
using Bankwise.Api.Models;
using Bankwise.Api.Services;
using Dapper;
using MySqlConnector;

namespace Bankwise.Api.Repositories;

public sealed class CustomerRepository
{
    private readonly MySqlConnectionFactory _db;

    public CustomerRepository(MySqlConnectionFactory db) => _db = db;

    public async Task<IEnumerable<CustomerSummaryDto>> SearchAsync(string? query, string? status, int limit = 150)
    {
        const string sql = """
            SELECT
                c.customer_id,
                c.first_name,
                c.last_name,
                c.email,
                c.phone,
                c.date_of_birth,
                c.address,
                c.city,
                c.created_at,
                c.customer_status,
                COALESCE(cas.total_accounts, 0) AS account_count,
                COALESCE(cas.total_balance, 0.00) AS total_balance
            FROM customers c
            LEFT JOIN customer_account_summary cas ON c.customer_id = cas.customer_id
            WHERE (@Status IS NULL OR c.customer_status = @Status)
              AND (
                    @Query IS NULL
                    OR CAST(c.customer_id AS CHAR) = @ExactQuery
                    OR CONCAT(c.first_name, ' ', c.last_name) LIKE @LikeQuery
                    OR c.email LIKE @LikeQuery
                    OR c.city LIKE @LikeQuery
                  )
            ORDER BY c.customer_id DESC
            LIMIT @Limit;
            """;

        var cleanQuery = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
        var cleanStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();

        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync<CustomerSummaryDto>(sql, new
        {
            Status = cleanStatus,
            Query = cleanQuery,
            ExactQuery = cleanQuery ?? string.Empty,
            LikeQuery = cleanQuery is null ? null : $"%{cleanQuery}%",
            Limit = Math.Clamp(limit, 1, 500)
        });
    }

    public async Task<CustomerSummaryDto?> GetByIdAsync(int customerId)
    {
        const string sql = """
            SELECT
                c.customer_id,
                c.first_name,
                c.last_name,
                c.email,
                c.phone,
                c.date_of_birth,
                c.address,
                c.city,
                c.created_at,
                c.customer_status,
                COALESCE(cas.total_accounts, 0) AS account_count,
                COALESCE(cas.total_balance, 0.00) AS total_balance
            FROM customers c
            LEFT JOIN customer_account_summary cas ON c.customer_id = cas.customer_id
            WHERE c.customer_id = @CustomerId
            LIMIT 1;
            """;

        await using var conn = _db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<CustomerSummaryDto>(sql, new { CustomerId = customerId });
    }

    public async Task<IEnumerable<AccountDetailDto>> GetCustomerAccountsAsync(int customerId)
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
            WHERE a.customer_id = @CustomerId
            ORDER BY a.account_id DESC;
            """;

        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync<AccountDetailDto>(sql, new { CustomerId = customerId });
    }

    /// <summary>
    /// Calls Stored Procedure GetCustomerTransactionHistory in MySQL.
    /// </summary>
    public async Task<IEnumerable<dynamic>> GetTransactionHistoryViaProcedureAsync(
        int customerId, DateTime? startDate = null, DateTime? endDate = null)
    {
        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync(
            "GetCustomerTransactionHistory",
            new
            {
                p_customer_id = customerId,
                p_start_date = startDate?.Date,
                p_end_date = endDate?.Date
            },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<int> CreateAsync(UpsertCustomerDto dto)
    {
        const string sql = """
            INSERT INTO customers (first_name, last_name, email, phone, date_of_birth, address, city, customer_status)
            VALUES (@FirstName, @LastName, @Email, @Phone, @DateOfBirth, @Address, @City, @CustomerStatus);
            SELECT LAST_INSERT_ID();
            """;

        var status = NormalizeCustomerStatus(dto.CustomerStatus);
        await using var conn = _db.CreateConnection();
        try
        {
            return await conn.ExecuteScalarAsync<int>(sql, new
            {
                FirstName = dto.FirstName.Trim(),
                LastName = dto.LastName.Trim(),
                Email = dto.Email.Trim().ToLowerInvariant(),
                Phone = dto.Phone.Trim(),
                DateOfBirth = dto.DateOfBirth.Date,
                Address = dto.Address.Trim(),
                City = dto.City.Trim(),
                CustomerStatus = status
            });
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new BusinessRuleException("A customer with the same email or phone number already exists.", 409);
        }
    }

    public async Task<bool> UpdateAsync(int customerId, UpsertCustomerDto dto)
    {
        const string sql = """
            UPDATE customers
            SET first_name = @FirstName,
                last_name = @LastName,
                email = @Email,
                phone = @Phone,
                date_of_birth = @DateOfBirth,
                address = @Address,
                city = @City,
                customer_status = @CustomerStatus
            WHERE customer_id = @CustomerId;
            """;

        var status = NormalizeCustomerStatus(dto.CustomerStatus);
        await using var conn = _db.CreateConnection();
        try
        {
            var affected = await conn.ExecuteAsync(sql, new
            {
                CustomerId = customerId,
                FirstName = dto.FirstName.Trim(),
                LastName = dto.LastName.Trim(),
                Email = dto.Email.Trim().ToLowerInvariant(),
                Phone = dto.Phone.Trim(),
                DateOfBirth = dto.DateOfBirth.Date,
                Address = dto.Address.Trim(),
                City = dto.City.Trim(),
                CustomerStatus = status
            });
            return affected > 0;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new BusinessRuleException("A customer with the same email or phone number already exists.", 409);
        }
    }

    private static string NormalizeCustomerStatus(string status)
    {
        var normalized = (status ?? "ACTIVE").Trim().ToUpperInvariant();
        if (normalized is not ("ACTIVE" or "INACTIVE" or "SUSPENDED"))
            throw new BusinessRuleException("Invalid customer status. Allowed: ACTIVE, INACTIVE, SUSPENDED.");
        return normalized;
    }
}
