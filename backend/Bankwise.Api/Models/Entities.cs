namespace Bankwise.Api.Models;

public sealed class Branch
{
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string BranchCode { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
}

public sealed class AccountType
{
    public int AccountTypeId { get; set; }
    public string TypeName { get; set; } = string.Empty;
    public decimal MinimumBalance { get; set; }
    public decimal InterestRate { get; set; }
}

public sealed class Customer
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
    public string CustomerStatus { get; set; } = "ACTIVE";
}

public sealed class Account
{
    public int AccountId { get; set; }
    public int CustomerId { get; set; }
    public int BranchId { get; set; }
    public int AccountTypeId { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public decimal CurrentBalance { get; set; }
    public DateTime OpeningDate { get; set; }
    public string AccountStatus { get; set; } = "ACTIVE";
}

public sealed class Employee
{
    public int EmployeeId { get; set; }
    public int? BranchId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "TELLER";
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}
