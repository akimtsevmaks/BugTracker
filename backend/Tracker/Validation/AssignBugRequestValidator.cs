using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class AssignBugRequestValidator : AbstractValidator<AssignBugRequest>
{
    public AssignBugRequestValidator()
    {
        RuleFor(request => request.MemberId)
            .Must(id => id.HasValue && id.Value != Guid.Empty)
            .WithMessage("Выберите разработчика");

        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия бага должна быть больше нуля");
    }
}