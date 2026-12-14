using Bankwise.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bankwise.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
public sealed class DashboardController : ControllerBase
{
    private readonly DashboardRepository _repo;

    public DashboardController(DashboardRepository repo) => _repo = repo;

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary()
        => Ok(await _repo.GetSummaryAsync());
}
