using Microsoft.AspNetCore.Mvc;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(UserAdministrationService userService, SessionService sessions) : ControllerBase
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
    [Consumes("application/json", "text/json", "application/*+json")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public Task<ActionResult<CreateUserResponse>> CreateUserAsync(
        [FromBody] CreateUserRequest request,
        CancellationToken ct = default) => CreateAsync(request, null, ct);

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UserPhoto.MaximumBytes + 65536)]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult<CreateUserResponse>> CreateUserWithPhotoAsync(
        [FromForm] CreateUserRequest request, IFormFile? photo, CancellationToken ct)
    {
        if (Request.Form.Files.Count == 0) return await CreateAsync(request, null, ct);
        var image = await ReadPhotoAsync(photo, ct);
        if (image is null) return InvalidPhoto();
        return await CreateAsync(request, image, ct);
    }

    [NonAction]
    private async Task<ActionResult<CreateUserResponse>> CreateAsync(CreateUserRequest request, UserPhoto? photo, CancellationToken ct)
    {
        var createdUser = await userService.CreateAsync(request, photo, ct);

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

    [HttpGet("{id:guid}/photo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetPhotoAsync(Guid id, CancellationToken ct)
    {
        var profile = await sessions.GetCurrentProfileAsync(User, ct);
        if (profile is null) return Unauthorized(new { status = 401, detail = "Не выполнен вход" });
        var photo = await userService.GetPhotoAsync(id, profile, ct);
        if (photo is null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(photo.Bytes, photo.ContentType);
    }

    [HttpPut("{id:guid}/photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UserPhoto.MaximumBytes + 65536)]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<IActionResult> SetPhotoAsync(Guid id, IFormFile? photo, CancellationToken ct)
    {
        var image = await ReadPhotoAsync(photo, ct);
        if (image is null) return InvalidPhoto();
        return await userService.SetPhotoAsync(id, image, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:guid}/photo")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<IActionResult> RemovePhotoAsync(Guid id, CancellationToken ct) =>
        await userService.SetPhotoAsync(id, null, ct) ? NoContent() : NotFound();

    [HttpDelete("{id:guid}")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<IActionResult> DeactivateUserAsync(Guid id, CancellationToken ct)
    {
        var result = await userService.DeactivateAsync(id, ct);
        if (!result.Found) return NotFound();
        if (result.Blockers.Count > 0) return Conflict(new
        {
            status = 409, detail = "У пользователя есть незавершённые задачи", blockers = result.Blockers
        });
        return NoContent();
    }

    private async Task<UserPhoto?> ReadPhotoAsync(IFormFile? photo, CancellationToken ct)
    {
        if (photo is null || Request.Form.Files.Count != 1 || photo.Length is 0 or > UserPhoto.MaximumBytes)
            return null;

        var bytes = new byte[checked((int)photo.Length)];
        await using var stream = photo.OpenReadStream();
        await stream.ReadExactlyAsync(bytes, ct);
        return UserPhoto.FromBytes(bytes);
    }

    private BadRequestObjectResult InvalidPhoto() =>
        BadRequest(new { status = 400, detail = "Выберите один файл PNG или JPEG размером до 3 МиБ" });
}