using FluentValidation;
using Tracker.DTOs;
using Tracker.Data.Enums;

namespace Tracker.Validation;

public sealed class CreateBugRequestValidator : AbstractValidator<CreateBugRequest>
{
    public CreateBugRequestValidator()
    {
        RuleFor(request => request.Title)
            .NotEmpty().WithMessage("Введите название бага");

        RuleFor(request => request.Description)
            .NotEmpty().WithMessage("Введите описание бага");

        RuleFor(request => request.ReproductionSteps)
            .NotEmpty().WithMessage("Введите шаги воспроизведения");

        RuleFor(request => request.Priority)
            .Must(priority => priority is nameof(BugPriority.Low) or nameof(BugPriority.Medium) or nameof(BugPriority.High)).WithMessage("Выберите приоритет");
    }
}