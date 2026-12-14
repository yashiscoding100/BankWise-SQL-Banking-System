using Bankwise.Api.Data;
using Bankwise.Api.DTOs;
using Bankwise.Api.Models;
using Dapper;

namespace Bankwise.Api.Repositories;

public sealed class AuthRepository
{
    private readonly MySqlConnectionFactory _db;

    public AuthRepository(MySqlConnectionFactory db) => _db = db;

    public async Task<Employee?> GetByUsernameAsync(string username)
    {
        const string sql = """
            SELECT employee_id, branch_id, full_name, username, email, password_hash, role, is_active, created_at
            FROM employees
            WHERE username = @Username
            LIMIT 1;
            """;

        await using var conn = _db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<Employee>(sql, new { Username = username });
    }

    public async Task<Employee?> GetByIdAsync(int employeeId)
    {
        const string sql = """
            SELECT employee_id, branch_id, full_name, username, email, password_hash, role, is_active, created_at
            FROM employees
            WHERE employee_id = @EmployeeId
            LIMIT 1;
            """;

        await using var conn = _db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<Employee>(sql, new { EmployeeId = employeeId });
    }

    public async Task UpdatePasswordAsync(int employeeId, string newHash)
    {
        const string sql = """
            UPDATE employees
            SET password_hash = @PasswordHash
            WHERE employee_id = @EmployeeId;
            """;

        await using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(sql, new { EmployeeId = employeeId, PasswordHash = newHash });
    }

    public async Task<IEnumerable<EmployeeProfileDto>> ListEmployeesAsync()
    {
        const string sql = """
            SELECT employee_id, branch_id, full_name, username, email, role
            FROM employees
            WHERE is_active = 1
            ORDER BY employee_id ASC;
            """;

        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync<EmployeeProfileDto>(sql);
    }
}
