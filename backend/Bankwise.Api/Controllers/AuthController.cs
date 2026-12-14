using System.Security.Claims;
using Bankwise.Api.DTOs;
using Bankwise.Api.Repositories;
using Bankwise.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bankwise.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthRepository _repo;
    private readonly JwtTokenService _jwt;

    public AuthController(AuthRepository repo, JwtTokenService jwt)
    {
        _repo = repo;
        _jwt = jwt;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto dto)
    {
        var emp = await _repo.GetByUsernameAsync(dto.Username.Trim());
        if (emp is null || !emp.IsActive || !PasswordHasher.Verify(dto.Password, emp.PasswordHash))
            return Unauthorized(new { error = "Invalid username or password." });

        var (token, expiresAt) = _jwt.GenerateToken(emp);
        return Ok(new LoginResponseDto
        {
            Token = token,
            ExpiresAt = expiresAt,
            Employee = new EmployeeProfileDto
            {
                EmployeeId = emp.EmployeeId,
                BranchId = emp.BranchId,
                FullName = emp.FullName,
                Username = emp.Username,
                Email = emp.Email,
                Role = emp.Role
            }
        });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<EmployeeProfileDto>> Me()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idStr, out var empId))
            return Unauthorized();

        var emp = await _repo.GetByIdAsync(empId);
        if (emp is null) return NotFound();

        return Ok(new EmployeeProfileDto
        {
            EmployeeId = emp.EmployeeId,
            BranchId = emp.BranchId,
            FullName = emp.FullName,
            Username = emp.Username,
            Email = emp.Email,
            Role = emp.Role
        });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idStr, out var empId))
            return Unauthorized();

        var emp = await _repo.GetByIdAsync(empId);
        if (emp is null) return NotFound();

        if (!PasswordHasher.Verify(dto.CurrentPassword, emp.PasswordHash))
            return BadRequest(new { error = "Current password is incorrect." });

        var newHash = PasswordHasher.Hash(dto.NewPassword);
        await _repo.UpdatePasswordAsync(empId, newHash);
        return Ok(new { message = "Password updated successfully." });
    }

    [Authorize(Roles = "ADMIN,MANAGER")]
    [HttpGet("employees")]
    public async Task<IActionResult> ListEmployees()
        => Ok(await _repo.ListEmployeesAsync());
}
