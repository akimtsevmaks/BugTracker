using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.Extensions.Options;
using Tracker.DTOs;

namespace Tracker.Infrastructure;

public sealed class MultipartRequestFormatter<T> : InputFormatter where T : class
{
    private readonly Func<T, List<UploadedFile>> _getFiles;

    public MultipartRequestFormatter(Func<T, List<UploadedFile>> getFiles)
    {
        _getFiles = getFiles;
        SupportedMediaTypes.Add("multipart/form-data");
    }

    protected override bool CanReadType(Type type) => type == typeof(T);

    public override async Task<InputFormatterResult> ReadRequestBodyAsync(InputFormatterContext context)
    {
        var http = context.HttpContext;
        var ct = http.RequestAborted;
        var services = http.RequestServices;
        var form = await http.Request.ReadFormAsync(ct);
        var data = form["data"];
        T? request = null;

        if (data.Count == 1 && !string.IsNullOrWhiteSpace(data[0]))
        {
            var json = services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
            try
            {
                request = JsonSerializer.Deserialize<T>(data[0]!, json);
            }
            catch (JsonException)
            {
                request = null;
            }
        }

        if (request is null)
        {
            context.ModelState.TryAddModelError("data", "Ожидается multipart-форма с одним полем data");
            return await InputFormatterResult.FailureAsync();
        }

        if (form.Files.Count == 0) return await InputFormatterResult.SuccessAsync(request);

        var validator = services.GetRequiredService<IValidator<IFormFileCollection>>();
        var result = await validator.ValidateAsync(form.Files, ct);

        if (!result.IsValid)
        {
            foreach (var error in result.Errors)
                context.ModelState.TryAddModelError("files", error.ErrorMessage);

            return await InputFormatterResult.FailureAsync();
        }

        var files = _getFiles(request);
        foreach (var file in form.Files)
        {
            var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
            var bytes = new byte[checked((int)file.Length)];

            await using var stream = file.OpenReadStream();
            await stream.ReadExactlyAsync(bytes, ct);

            files.Add(new UploadedFile(name, bytes));
        }

        return await InputFormatterResult.SuccessAsync(request);
    }
}