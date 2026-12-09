using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Tracker.DTOs;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/session")]
public sealed class SessionController(SessionService sessionService) : ControllerBase
{
    [HttpPost("admin/login")]
    public async Task<ActionResult<AccountProfile>> AdminLoginAsync(
        [FromBody] SignInRequest request,
        CancellationToken ct)
    {
        var session = await sessionService.AuthenticateAdminAsync(request, ct);
        return await CompleteLoginAsync(session);
    }

    [HttpPost("login")]
    public async Task<ActionResult<AccountProfile>> UserLoginAsync(
        [FromBody] SignInRequest request,
        CancellationToken ct)
    {
        var session = await sessionService.AuthenticateUserAsync(request, ct);
        return await CompleteLoginAsync(session);
    }

    [HttpGet]
    public async Task<ActionResult<AccountProfile>> GetCurrentProfileAsync(CancellationToken ct)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        return Ok(profile);
    }

    [HttpPost("logout")]
    public async Task<ActionResult> LogoutAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpPost("password")]
    public async Task<ActionResult<AccountProfile>> ChangePasswordAsync(
        [FromBody] ChangePasswordRequest request,
        CancellationToken ct)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        if (profile.IsAdmin)
            return StatusCode(403, new { status = 403, detail = "Данный способ смены пароля вам не доступен" });

        var session = await sessionService.ChangePasswordAsync(User, request, ct);

        if (session is null)
            return Unauthorized(new { status = 401, detail = "Текущий пароль неверный" });

        return await CompleteLoginAsync(session);
    }

    private async Task<ActionResult<AccountProfile>> CompleteLoginAsync(AuthenticatedSession? session)
    {
        if (session is null)
            return Unauthorized(new { status = 401, detail = "Неверный логин или пароль" });

        await HttpContext.SignInAsync(SessionService.CreatePrincipal(session));
        return Ok(session.Profile);
    }
}