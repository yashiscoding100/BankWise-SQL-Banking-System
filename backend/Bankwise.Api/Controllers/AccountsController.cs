using Bankwise.Api.DTOs;
using Bankwise.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bankwise.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/accounts")]
public sealed class AccountsController : ControllerBase
{
    private readonly AccountRepository _repo;

    public AccountsController(AccountRepository repo) => _repo = repo;

    [HttpGet("meta")]
    public async Task<IActionResult> GetMetadata()
    {
        var (branches, accountTypes) = await _repo.GetMetadataAsync();
        return Ok(new { branches, accountTypes });
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? accountNumber,
        [FromQuery] int? accountTypeId,
        [FromQuery] string? status,
        [FromQuery] int? customerId,
        [FromQuery] int limit = 150)
        => Ok(await _repo.SearchAsync(accountNumber, accountTypeId, status, customerId, limit));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var account = await _repo.GetByIdAsync(id);
        if (account is null) return NotFound(new { error = "Account not found." });

        var transactions = await _repo.GetAccountTransactionsAsync(id);
        return Ok(new { account, transactions });
    }

    [HttpGet("{id:int}/transactions")]
    public async Task<IActionResult> GetTransactions(int id, [FromQuery] int limit = 100)
        => Ok(await _repo.GetAccountTransactionsAsync(id, limit));

    [Authorize(Roles = "ADMIN,MANAGER,TELLER")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateAccountDto dto)
    {
        var id = await _repo.CreateAsync(dto);
        var created = await _repo.GetByIdAsync(id);
        return CreatedAtAction(nameof(GetById), new { id }, created);
    }

    [Authorize(Roles = "ADMIN,MANAGER")]
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateAccountStatusDto dto)
    {
        var ok = await _repo.UpdateStatusAsync(id, dto.AccountStatus);
        if (!ok) return NotFound(new { error = "Account not found." });
        return Ok(await _repo.GetByIdAsync(id));
    }
}
