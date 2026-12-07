using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class ChangeBugDeadlineRequestValidator : AbstractValidator<ChangeBugDeadlineRequest>
{
    public ChangeBugDeadlineRequestValidator()
    {
        RuleFor(request => request.HasDeadline)
            .Equal(true)
            .WithMessage("Передайте поле deadline");

        RuleFor(request => request.Reason)
            .NotEmpty()
            .WithMessage("Укажите основание дедлайна");

        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия бага должна быть больше нуля");
    }
}