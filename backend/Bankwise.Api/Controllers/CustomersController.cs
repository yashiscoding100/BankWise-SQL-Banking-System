using Bankwise.Api.DTOs;
using Bankwise.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bankwise.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/customers")]
public sealed class CustomersController : ControllerBase
{
    private readonly CustomerRepository _repo;

    public CustomersController(CustomerRepository repo) => _repo = repo;

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? q, [FromQuery] string? status, [FromQuery] int limit = 150)
        => Ok(await _repo.SearchAsync(q, status, limit));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var customer = await _repo.GetByIdAsync(id);
        if (customer is null) return NotFound(new { error = "Customer not found." });

        var accounts = await _repo.GetCustomerAccountsAsync(id);
        var transactions = await _repo.GetTransactionHistoryViaProcedureAsync(id);
        return Ok(new { customer, accounts, transactions });
    }

    [HttpGet("{id:int}/transactions")]
    public async Task<IActionResult> GetTransactions(
        int id, [FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate)
        => Ok(await _repo.GetTransactionHistoryViaProcedureAsync(id, startDate, endDate));

    [Authorize(Roles = "ADMIN,MANAGER,TELLER")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UpsertCustomerDto dto)
    {
        var id = await _repo.CreateAsync(dto);
        var created = await _repo.GetByIdAsync(id);
        return CreatedAtAction(nameof(GetById), new { id }, created);
    }

    [Authorize(Roles = "ADMIN,MANAGER,TELLER")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpsertCustomerDto dto)
    {
        var updated = await _repo.UpdateAsync(id, dto);
        if (!updated) return NotFound(new { error = "Customer not found." });
        return Ok(await _repo.GetByIdAsync(id));
    }
}
