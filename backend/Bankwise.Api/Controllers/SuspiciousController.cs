using Bankwise.Api.DTOs;
using Bankwise.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bankwise.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/suspicious")]
public sealed class SuspiciousController : ControllerBase
{
    private readonly SuspiciousActivityRepository _repo;

    public SuspiciousController(SuspiciousActivityRepository repo) => _repo = repo;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? riskLevel, [FromQuery] string? status)
        => Ok(await _repo.ListAsync(riskLevel, status));

    [Authorize(Roles = "ADMIN,MANAGER,ANALYST")]
    [HttpPost("scan")]
    public async Task<IActionResult> RunScan()
    {
        var newAlerts = await _repo.RunSqlRuleScanAsync();
        return Ok(new { newAlertsInserted = newAlerts, message = $"Simulated rule scan complete. {newAlerts} new alert(s) added." });
    }

    [Authorize(Roles = "ADMIN,MANAGER,ANALYST")]
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateAlertStatusDto dto)
    {
        var ok = await _repo.UpdateStatusAsync(id, dto.InvestigationStatus);
        if (!ok) return NotFound(new { error = "Alert not found." });
        return Ok(new { alertId = id, investigationStatus = dto.InvestigationStatus.ToUpperInvariant() });
    }
}
