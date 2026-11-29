using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Tracker.Services.Accounts;

namespace Tracker.Infrastructure;

public sealed class AdminAuthorizationFilter(SessionService sessionService) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var profile = await sessionService.GetCurrentAdminAsync(context.HttpContext.User, context.HttpContext.RequestAborted);

        if (profile is null)
            context.Result =
                new UnauthorizedObjectResult(new { status = 401, detail = "Требуется действующий сеанс админа" });
    }
}