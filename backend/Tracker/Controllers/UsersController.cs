using Microsoft.AspNetCore.Mvc;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(UserAdministrationService userService) : ControllerBase
{
    [HttpGet]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult<List<AccountProfile>>> GetAllUsersAsync(CancellationToken ct = default)
    {
        var users = await userService.GetAllUsersAsync(ct);
        return Ok(users);
    }

    [HttpGet("{id:guid}")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult<AccountProfile>> GetUserAsync(
        Guid id,
        CancellationToken ct = default)
    {
        var user = await userService.GetUserAsync(id, ct);
        
        if (user is null)
            return NotFound();
        
        return Ok(user);
    }
    
    [HttpPost]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult<CreateUserResponse>> CreateUserAsync(
        [FromBody] CreateUserRequest request,
        CancellationToken ct = default)
    {
        var createdUser = await userService.CreateAsync(request, ct);

        if (createdUser is null)
            return Conflict(new { status = 409, detail = "Пользователь с данным логином уже существует" });
        
        return Ok(createdUser);
    }

    [HttpPost("{id:guid}/reset")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult> ResetPasswordAsync(
        Guid id,
        [FromBody] ResetPasswordRequest request,
        CancellationToken ct = default)
    {
        var userExists = await userService.ResetPasswordAsync(id, request, ct);

        if (!userExists) return NotFound();
        
        return NoContent();
    }
}