using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class CreateProjectRequestValidator : AbstractValidator<CreateProjectRequest>
{
    public CreateProjectRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().WithMessage("Введите название проекта");

        RuleFor(request => request.Description).NotEmpty().WithMessage("Введите описание проекта");

        RuleFor(request => request.RepositoryUrl).NotNull().WithMessage("Если ссылки нет, передайте пустую строку")
            .Must(url => string.IsNullOrWhiteSpace(url) || Uri.IsWellFormedUriString(url.Trim(), UriKind.Absolute))
            .WithMessage("Введите полный адрес репозитория");
    }
}