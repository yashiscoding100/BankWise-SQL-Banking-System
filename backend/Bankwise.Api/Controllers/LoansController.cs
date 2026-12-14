using Bankwise.Api.DTOs;
using Bankwise.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bankwise.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/loans")]
public sealed class LoansController : ControllerBase
{
    private readonly LoanRepository _repo;

    public LoansController(LoanRepository repo) => _repo = repo;

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? search, [FromQuery] string? status, [FromQuery] string? loanType)
        => Ok(await _repo.SearchAsync(search, status, loanType));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var (loan, payments) = await _repo.GetDetailsAsync(id);
        if (loan is null) return NotFound(new { error = "Loan not found." });
        return Ok(new { loan, payments });
    }

    [Authorize(Roles = "ADMIN,MANAGER,TELLER")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateLoanDto dto)
    {
        var id = await _repo.CreateAsync(dto);
        var (loan, payments) = await _repo.GetDetailsAsync(id);
        return CreatedAtAction(nameof(GetById), new { id }, new { loan, payments });
    }

    [Authorize(Roles = "ADMIN,MANAGER,TELLER")]
    [HttpPost("{id:int}/payments")]
    public async Task<IActionResult> RecordPayment(int id, [FromBody] CreateLoanPaymentDto dto)
        => Ok(await _repo.RecordPaymentAsync(id, dto));
}
