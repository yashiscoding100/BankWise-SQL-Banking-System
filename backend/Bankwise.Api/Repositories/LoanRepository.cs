using System.Data;
using Bankwise.Api.Data;
using Bankwise.Api.DTOs;
using Bankwise.Api.Services;
using Dapper;

namespace Bankwise.Api.Repositories;

public sealed class LoanRepository
{
    private readonly MySqlConnectionFactory _db;

    public LoanRepository(MySqlConnectionFactory db) => _db = db;

    public async Task<IEnumerable<LoanSummaryDto>> SearchAsync(string? search, string? status, string? loanType)
    {
        const string sql = """
            SELECT
                loan_id,
                customer_id,
                customer_name,
                branch_id,
                branch_name,
                loan_type,
                principal_amount,
                interest_rate,
                tenure_months,
                loan_start_date,
                loan_status,
                total_payable,
                total_paid,
                outstanding_balance,
                completed_payments
            FROM loan_outstanding_summary
            WHERE (@Status IS NULL OR loan_status = @Status)
              AND (@LoanType IS NULL OR loan_type = @LoanType)
              AND (
                    @Search IS NULL
                    OR CAST(loan_id AS CHAR) = @ExactSearch
                    OR customer_name LIKE @LikeSearch
                    OR branch_name LIKE @LikeSearch
                  )
            ORDER BY loan_id DESC;
            """;

        var cleanSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var cleanStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();
        var cleanType = string.IsNullOrWhiteSpace(loanType) ? null : loanType.Trim().ToUpperInvariant();

        await using var conn = _db.CreateConnection();
        return await conn.QueryAsync<LoanSummaryDto>(sql, new
        {
            Status = cleanStatus,
            LoanType = cleanType,
            Search = cleanSearch,
            ExactSearch = cleanSearch ?? string.Empty,
            LikeSearch = cleanSearch is null ? null : $"%{cleanSearch}%"
        });
    }

    public async Task<(LoanSummaryDto? Loan, IEnumerable<LoanPaymentItemDto> Payments)> GetDetailsAsync(int loanId)
    {
        const string loanSql = """
            SELECT
                loan_id, customer_id, customer_name, branch_id, branch_name,
                loan_type, principal_amount, interest_rate, tenure_months,
                loan_start_date, loan_status, total_payable, total_paid,
                outstanding_balance, completed_payments
            FROM loan_outstanding_summary
            WHERE loan_id = @LoanId
            LIMIT 1;
            """;

        const string paySql = """
            SELECT payment_id, loan_id, payment_amount, payment_date, payment_status
            FROM loan_payments
            WHERE loan_id = @LoanId
            ORDER BY payment_date DESC, payment_id DESC;
            """;

        await using var conn = _db.CreateConnection();
        var loan = await conn.QuerySingleOrDefaultAsync<LoanSummaryDto>(loanSql, new { LoanId = loanId });
        if (loan is null)
            return (null, []);

        var payments = await conn.QueryAsync<LoanPaymentItemDto>(paySql, new { LoanId = loanId });
        return (loan, payments);
    }

    public async Task<int> CreateAsync(CreateLoanDto dto)
    {
        var loanType = (dto.LoanType ?? string.Empty).Trim().ToUpperInvariant();
        if (loanType is not ("HOME" or "PERSONAL" or "EDUCATION" or "AUTO" or "BUSINESS"))
            throw new BusinessRuleException("Invalid loan type. Allowed: HOME, PERSONAL, EDUCATION, AUTO, BUSINESS.");

        await using var conn = _db.CreateConnection();
        var customerOk = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM customers WHERE customer_id = @CustomerId AND customer_status = 'ACTIVE';",
            new { dto.CustomerId });
        if (customerOk == 0)
            throw new BusinessRuleException("Customer not found or not ACTIVE.", 404);

        var branchOk = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM branches WHERE branch_id = @BranchId;",
            new { dto.BranchId });
        if (branchOk == 0)
            throw new BusinessRuleException("Branch not found.", 404);

        const string insertSql = """
            INSERT INTO loans (customer_id, branch_id, loan_type, principal_amount, interest_rate, tenure_months, loan_start_date, loan_status)
            VALUES (@CustomerId, @BranchId, @LoanType, @PrincipalAmount, @InterestRate, @TenureMonths, @LoanStartDate, 'ACTIVE');
            SELECT LAST_INSERT_ID();
            """;

        return await conn.ExecuteScalarAsync<int>(insertSql, new
        {
            dto.CustomerId,
            dto.BranchId,
            LoanType = loanType,
            dto.PrincipalAmount,
            dto.InterestRate,
            dto.TenureMonths,
            LoanStartDate = (dto.LoanStartDate ?? DateTime.Today).Date
        });
    }

    public async Task<LoanSummaryDto> RecordPaymentAsync(int loanId, CreateLoanPaymentDto dto)
    {
        if (dto.PaymentAmount <= 0)
            throw new BusinessRuleException("Payment amount must be greater than zero.");

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        try
        {
            const string lockSql = """
                SELECT loan_id, principal_amount, interest_rate, tenure_months, loan_status
                FROM loans
                WHERE loan_id = @LoanId
                FOR UPDATE;
                """;
            var loan = await conn.QuerySingleOrDefaultAsync<dynamic>(lockSql, new { LoanId = loanId }, tx)
                       ?? throw new BusinessRuleException($"Loan ID {loanId} not found.", 404);

            string status = loan.loan_status;
            if (status is "CLOSED" or "PENDING")
                throw new BusinessRuleException($"Cannot record repayment for a loan in {status} status.", 409);

            decimal principal = loan.principal_amount;
            decimal rate = loan.interest_rate;
            int tenure = loan.tenure_months;
            decimal totalPayable = Math.Round(principal * (1m + (rate / 100m) * (tenure / 12m)), 2);

            var totalPaidBefore = await conn.ExecuteScalarAsync<decimal>(
                "SELECT COALESCE(SUM(payment_amount), 0.00) FROM loan_payments WHERE loan_id = @LoanId AND payment_status = 'COMPLETED';",
                new { LoanId = loanId }, tx);

            var outstandingBefore = Math.Max(0.00m, totalPayable - totalPaidBefore);
            if (outstandingBefore <= 0.00m)
                throw new BusinessRuleException("This loan has already been repaid in full.", 409);

            if (dto.PaymentAmount > outstandingBefore)
                throw new BusinessRuleException(
                    $"Payment {dto.PaymentAmount:N2} exceeds remaining outstanding balance {outstandingBefore:N2}.", 409);

            await conn.ExecuteAsync(
                "INSERT INTO loan_payments (loan_id, payment_amount, payment_date, payment_status) VALUES (@LoanId, @Amount, NOW(), 'COMPLETED');",
                new { LoanId = loanId, Amount = dto.PaymentAmount }, tx);

            if (outstandingBefore - dto.PaymentAmount <= 0.00m)
            {
                await conn.ExecuteAsync(
                    "UPDATE loans SET loan_status = 'CLOSED' WHERE loan_id = @LoanId;",
                    new { LoanId = loanId }, tx);
            }

            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }

        var (updated, _) = await GetDetailsAsync(loanId);
        return updated!;
    }
}
