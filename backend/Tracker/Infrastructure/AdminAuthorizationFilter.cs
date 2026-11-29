using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Tracker.Services.Accounts;

namespace Tracker.Infrastructure;

public sealed class AdminAuthorizationFilter(SessionService sessionService) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var profile = await sessionService.GetCurrentProfileAsync(context.HttpContext.User, context.HttpContext.RequestAborted);

        if (profile is null)
        {
            context.Result = new UnauthorizedObjectResult(new { status = 401, detail = "Требуется действующий сеанс" });
            return;
        }
        
        if (!profile!.IsAdmin)
            context.Result = new ObjectResult(new { status = 403, detail = "Требуется действующий сеанс админа" })
                { StatusCode = StatusCodes.Status403Forbidden };
    }
}