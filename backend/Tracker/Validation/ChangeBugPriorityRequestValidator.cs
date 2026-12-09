using FluentValidation;
using Tracker.Data.Enums;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class ChangeBugPriorityRequestValidator : AbstractValidator<ChangeBugPriorityRequest>
{
    public ChangeBugPriorityRequestValidator()
    {
        RuleFor(request => request.Priority)
            .Must(priority => priority is nameof(BugPriority.Low) or nameof(BugPriority.Medium) or nameof(BugPriority.High))
            .WithMessage("Выберите приоритет");

        RuleFor(request => request.Reason)
            .NotEmpty()
            .WithMessage("Укажите основание смены приоритета");

        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия бага должна быть больше нуля");
    }
}