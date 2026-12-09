using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Tracker.Data.Enums;
using Tracker.Services;

namespace Tracker.Infrastructure;

[AttributeUsage(AttributeTargets.Method)]
public sealed class ProjectUploadAttribute(ProjectRole requiredRole = ProjectRole.None) : Attribute, IAsyncAuthorizationFilter
{
    public const int MaxRequestBytes = 16 * 1024 * 1024;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var routes = context.RouteData.Values;
        var projectId = Guid.Parse(routes["projectId"]!.ToString()!);
        Guid? bugId = routes.TryGetValue("bugId", out var value) ? Guid.Parse(value!.ToString()!) : null;

        var service = http.RequestServices.GetRequiredService<AttachmentService>();
        var outcome = await service.CheckUploadAsync(projectId, bugId, requiredRole, http.User, http.RequestAborted);

        // ReSharper disable once SwitchExpressionHandlesSomeKnownEnumValuesWithExceptionInDefault
        context.Result = outcome switch
        {
            Outcome.Done =>
                null,
            Outcome.SignedOut =>
                new UnauthorizedObjectResult(new { status = 401, detail = "Не выполнен вход" }),
            Outcome.Forbidden =>
                new ObjectResult(new { status = 403, detail = "Нет прав для операции" }) { StatusCode = StatusCodes.Status403Forbidden },
            Outcome.NotFound =>
                new NotFoundResult(),
            Outcome.Conflict =>
                new ConflictObjectResult(new { status = 409, detail = "Баг закрыт" }),
            _ => throw new InvalidOperationException()
        };
    }
}