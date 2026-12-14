using Bankwise.Api.DTOs;
using Bankwise.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bankwise.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/transactions")]
public sealed class TransactionsController : ControllerBase
{
    private readonly TransactionRepository _repo;

    public TransactionsController(TransactionRepository repo) => _repo = repo;

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? search,
        [FromQuery] string? type,
        [FromQuery] string? status,
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int limit = 200)
        => Ok(await _repo.SearchAsync(search, type, status, startDate, endDate, limit));

    [Authorize(Roles = "ADMIN,MANAGER,TELLER")]
    [HttpPost("deposit")]
    public async Task<IActionResult> Deposit([FromBody] DepositWithdrawDto dto)
        => Ok(await _repo.DepositAsync(dto));

    [Authorize(Roles = "ADMIN,MANAGER,TELLER")]
    [HttpPost("withdraw")]
    public async Task<IActionResult> Withdraw([FromBody] DepositWithdrawDto dto)
        => Ok(await _repo.WithdrawAsync(dto));

    [Authorize(Roles = "ADMIN,MANAGER,TELLER")]
    [HttpPost("transfer")]
    public async Task<IActionResult> Transfer([FromBody] TransferRequestDto dto)
        => Ok(await _repo.TransferAsync(dto));
}
