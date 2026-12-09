using FluentValidation;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.DTOs;
using Tracker.Health;
using Tracker.Infrastructure;
using Tracker.Services;
using Tracker.Services.Accounts;
using Tracker.Validation;

var initialAdmin = args is ["initial-admin"];
var migrate = args is ["migrate"];
var resetAdminPassword = args is ["reset-admin-password"];

var builder = WebApplication.CreateBuilder(initialAdmin || migrate || resetAdminPassword ? [] : args);

builder.Services.AddControllers(options =>
{
    AddMultipart<CreateBugRequest>(r => r.Files);
    AddMultipart<CreateReportRequest>(r => r.Files);
    AddMultipart<CreateCommentRequest>(r => r.Files);
    options.Filters.Add<RequestValidationFilter>();

    // ReSharper disable once SeparateLocalFunctionsWithJumpStatement
    void AddMultipart<T>(Func<T, List<UploadedFile>> getFiles) where T : class =>
        options.InputFormatters.Add(new MultipartRequestFormatter<T>(getFiles)
        {
            SupportedMediaTypes = { "multipart/form-data" }
        });
}).ConfigureApiBehaviorOptions(options =>
{
    options.SuppressMapClientErrors = true;
    options.InvalidModelStateResponseFactory = context =>
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Extensions =
            {
                ["code"] = "invalid_request"
            }
        };

        return new BadRequestObjectResult(problem);
    };
});

var connectionString =
    builder.Configuration.GetConnectionString(initialAdmin || migrate || resetAdminPassword ? "MigratorConnection" : "ApiConnection");

builder.Services.AddDbContext<TrackerDbContext>(options =>
    options.UseNpgsql(connectionString, postgres =>
    {
        postgres.MigrationsHistoryTable("__EFMigrationsHistory", "bugtracker");

        postgres.MapEnum<AttemptResult>("attempt_result", "bugtracker");
        postgres.MapEnum<BugPriority>("bug_priority", "bugtracker");
        postgres.MapEnum<BugState>("bug_state", "bugtracker");
        postgres.MapEnum<HistoryProperty>("history_property", "bugtracker");
        postgres.MapEnum<ReportState>("report_state", "bugtracker");
    }));

builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<UserAdministrationService>();
builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<ProjectActors>();
builder.Services.AddScoped<TaskBlockerService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<BugService>();
builder.Services.AddScoped<AttachmentService>();
builder.Services.AddScoped<NotificationService>();

builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "tracker.session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(1);
    options.SlidingExpiration = true;
});

builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database_check");

var app = builder.Build();

if (migrate)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<TrackerDbContext>();

    await db.Database.MigrateAsync();
    return;
}

if (initialAdmin)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<TrackerDbContext>();

    var created = await AdminInitialization.CreateIfMissingAsync(db, app.Configuration["ADMIN_PASSWORD"]);

    Console.WriteLine(created ? "Админ создан" : "Админ уже существует");
    return;
}

if (resetAdminPassword)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<TrackerDbContext>();

    await AdminPasswordReset.ResetPasswordAsync(db, app.Configuration["ADMIN_PASSWORD"]);

    Console.WriteLine("Пароль админа изменен");
    return;
}

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(Path.Combine(AppContext.BaseDirectory, "frontend"))
});

app.UseRouting();

app.Use(async (context, next) =>
{
    var isWriteRequest =
        HttpMethods.IsPost(context.Request.Method) ||
        HttpMethods.IsPut(context.Request.Method) ||
        HttpMethods.IsPatch(context.Request.Method) ||
        HttpMethods.IsDelete(context.Request.Method);

    var isControllerAction = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null;

    if (isWriteRequest && isControllerAction && context.Request.Headers["X-Requested-With"] != "BugTracker")
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { status = 403, detail = "Нет прав для операции" });
        return;
    }

    await next();
});

app.UseAuthentication();
app.MapGet("/", () => Results.Redirect("/html/index.html"));
app.MapControllers();

app.Run();