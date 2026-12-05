using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class TakeBugRequestValidator : AbstractValidator<TakeBugRequest>
{
    public TakeBugRequestValidator()
    {
        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия бага должна быть больше нуля");
    }
}