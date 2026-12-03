using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class UpdateProjectRequestValidator : AbstractValidator<UpdateProjectRequest>
{
    public UpdateProjectRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Введите название проекта")
            .When(request => request.Name is not null);

        RuleFor(request => request.Description)
            .NotEmpty().WithMessage("Введите описание проекта")
            .When(request => request.Description is not null);

        RuleFor(request => request.RepositoryUrl)
            .Must(url => string.IsNullOrWhiteSpace(url) || Uri.IsWellFormedUriString(url.Trim(), UriKind.Absolute))
            .WithMessage("Введите полный адрес репозитория");
    }
}