using Microsoft.AspNetCore.Mvc;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(UserAdministrationService userService) : ControllerBase
{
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
}