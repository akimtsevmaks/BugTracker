using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Tracker.DTOs;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/session")]
public sealed class SessionController(SessionService service) : ControllerBase
{
    [HttpPost("admin/login")]
    public async Task<ActionResult<AccountProfile>> AdminLoginAsync(
        [FromBody] SignInRequest signInRequest,
        CancellationToken ct)
    {
        var session = await service.AuthenticateAdminAsync(signInRequest, ct);
        
        if (session is null) 
            return Unauthorized(new { status = 401, detail = "Неверный логин или пароль" });

        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, session.Profile.Id.ToString()),
            new Claim("profile_kind", "admin"),
            new Claim("credential_version", session.CredentialVersion)
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return Ok(session.Profile);
    }

    [HttpGet]
    public async Task<ActionResult<AccountProfile>> GetCurrentProfileAsync(CancellationToken ct)
    {
        var profile = await service.GetCurrentAdminAsync(User, ct);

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
}