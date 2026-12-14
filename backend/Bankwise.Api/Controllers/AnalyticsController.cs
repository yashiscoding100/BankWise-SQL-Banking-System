using Bankwise.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bankwise.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/analytics")]
public sealed class AnalyticsController : ControllerBase
{
    private readonly AnalyticsRepository _repo;

    public AnalyticsController(AnalyticsRepository repo) => _repo = repo;

    [HttpGet("catalog")]
    public IActionResult GetCatalog() => Ok(_repo.GetCatalog());

    [HttpGet("run/{queryKey}")]
    public async Task<IActionResult> RunQuery(string queryKey)
        => Ok(await _repo.RunQueryAsync(queryKey));

    [HttpGet("branch-procedure")]
    public async Task<IActionResult> BranchProcedure([FromQuery] int? branchId)
        => Ok(await _repo.GetBranchProcedureSummaryAsync(branchId));
}
