using System.ComponentModel.DataAnnotations;

namespace Bankwise.Api.DTOs;

// Auth
public sealed class LoginRequestDto
{
    [Required] public string Username { get; set; } = string.Empty;
    [Required] public string Password { get; set; } = string.Empty;
}

public sealed class LoginResponseDto
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public EmployeeProfileDto Employee { get; set; } = new();
}

public sealed class EmployeeProfileDto
{
    public int EmployeeId { get; set; }
    public int? BranchId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}

public sealed class ChangePasswordDto
{
    [Required] public string CurrentPassword { get; set; } = string.Empty;
    [Required, MinLength(6)] public string NewPassword { get; set; } = string.Empty;
}

// Dashboard
public sealed class DashboardKpisDto
{
    public int TotalCustomers { get; set; }
    public int TotalActiveAccounts { get; set; }
    public decimal TotalDeposits { get; set; }
    public decimal TotalWithdrawals { get; set; }
    public decimal TotalLoanAmount { get; set; }
    public int TotalTransactions { get; set; }
    public int PendingSuspiciousAlerts { get; set; }
}

public sealed class MonthlyCashFlowDto
{
    public string MonthLabel { get; set; } = string.Empty;
    public decimal TotalDeposits { get; set; }
    public decimal TotalWithdrawals { get; set; }
    public int TotalTransactions { get; set; }
}

public sealed class CategoryMetricDto
{
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal TotalAmount { get; set; }
}

public sealed class DashboardSummaryDto
{
    public DashboardKpisDto Kpis { get; set; } = new();
    public List<MonthlyCashFlowDto> MonthlyCashFlow { get; set; } = [];
    public List<CategoryMetricDto> AccountsByType { get; set; } = [];
    public List<CategoryMetricDto> LoansByType { get; set; } = [];
    public List<SuspiciousAlertDto> RecentAlerts { get; set; } = [];
}

// Customers
public sealed class CustomerSummaryDto
{
    public int CustomerId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string CustomerStatus { get; set; } = string.Empty;
    public int AccountCount { get; set; }
    public decimal TotalBalance { get; set; }
}

public sealed class UpsertCustomerDto
{
    [Required, StringLength(50)] public string FirstName { get; set; } = string.Empty;
    [Required, StringLength(50)] public string LastName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(120)] public string Email { get; set; } = string.Empty;
    [Required, StringLength(20)] public string Phone { get; set; } = string.Empty;
    [Required] public DateTime DateOfBirth { get; set; }
    [Required, StringLength(255)] public string Address { get; set; } = string.Empty;
    [Required, StringLength(60)] public string City { get; set; } = string.Empty;
    public string CustomerStatus { get; set; } = "ACTIVE";
}

// Accounts
public sealed class AccountDetailDto
{
    public int AccountId { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public int AccountTypeId { get; set; }
    public string AccountType { get; set; } = string.Empty;
    public decimal MinimumBalance { get; set; }
    public decimal InterestRate { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public decimal CurrentBalance { get; set; }
    public DateTime OpeningDate { get; set; }
    public string AccountStatus { get; set; } = string.Empty;
}

public sealed class CreateAccountDto
{
    [Required] public int CustomerId { get; set; }
    [Required] public int BranchId { get; set; }
    [Required] public int AccountTypeId { get; set; }
    [StringLength(20)] public string? AccountNumber { get; set; }
    [Range(0, 1000000000)] public decimal InitialDeposit { get; set; }
}

public sealed class UpdateAccountStatusDto
{
    [Required] public string AccountStatus { get; set; } = string.Empty;
}

// Transactions
public sealed class TransactionItemDto
{
    public long TransactionId { get; set; }
    public int AccountId { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string TransactionType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime TransactionDate { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string TransactionStatus { get; set; } = string.Empty;
}

public sealed class DepositWithdrawDto
{
    [Required] public int AccountId { get; set; }
    [Range(0.01, 100000000)] public decimal Amount { get; set; }
    [StringLength(255)] public string? Description { get; set; }
}

public sealed class TransferRequestDto
{
    [Required] public int SourceAccountId { get; set; }
    [Required] public int DestinationAccountId { get; set; }
    [Range(0.01, 100000000)] public decimal Amount { get; set; }
    [StringLength(255)] public string? Description { get; set; }
}

public sealed class TransactionExecutionResultDto
{
    public string ReferenceNumber { get; set; } = string.Empty;
    public decimal SourceNewBalance { get; set; }
    public decimal? DestinationNewBalance { get; set; }
    public bool SuspiciousAlertGenerated { get; set; }
    public string Message { get; set; } = string.Empty;
}

// Loans
public sealed class LoanSummaryDto
{
    public int LoanId { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string LoanType { get; set; } = string.Empty;
    public decimal PrincipalAmount { get; set; }
    public decimal InterestRate { get; set; }
    public int TenureMonths { get; set; }
    public DateTime LoanStartDate { get; set; }
    public string LoanStatus { get; set; } = string.Empty;
    public decimal TotalPayable { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal OutstandingBalance { get; set; }
    public int CompletedPayments { get; set; }
}

public sealed class CreateLoanDto
{
    [Required] public int CustomerId { get; set; }
    [Required] public int BranchId { get; set; }
    [Required] public string LoanType { get; set; } = string.Empty;
    [Range(1000, 100000000)] public decimal PrincipalAmount { get; set; }
    [Range(0, 50)] public decimal InterestRate { get; set; }
    [Range(1, 360)] public int TenureMonths { get; set; }
    public DateTime? LoanStartDate { get; set; }
}

public sealed class LoanPaymentItemDto
{
    public int PaymentId { get; set; }
    public int LoanId { get; set; }
    public decimal PaymentAmount { get; set; }
    public DateTime PaymentDate { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
}

public sealed class CreateLoanPaymentDto
{
    [Range(1, 100000000)] public decimal PaymentAmount { get; set; }
}

// Suspicious Activity
public sealed class SuspiciousAlertDto
{
    public int AlertId { get; set; }
    public long TransactionId { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public decimal TransactionAmount { get; set; }
    public string TransactionType { get; set; } = string.Empty;
    public string AlertReason { get; set; } = string.Empty;
    public string RiskLevel { get; set; } = string.Empty;
    public DateTime AlertDate { get; set; }
    public string InvestigationStatus { get; set; } = string.Empty;
}

public sealed class UpdateAlertStatusDto
{
    [Required] public string InvestigationStatus { get; set; } = string.Empty;
}

// SQL Analytics
public sealed class AnalyticsQueryDefinitionDto
{
    public string Key { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string BusinessQuestion { get; set; } = string.Empty;
    public string SqlConcept { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Sql { get; set; } = string.Empty;
}

public sealed class AnalyticsQueryResultDto
{
    public AnalyticsQueryDefinitionDto Metadata { get; set; } = new();
    public List<string> Columns { get; set; } = [];
    public List<Dictionary<string, object?>> Rows { get; set; } = [];
    public long ExecutionMs { get; set; }
}
