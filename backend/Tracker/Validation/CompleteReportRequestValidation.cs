using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class CompleteReportRequestValidation : AbstractValidator<CompleteReportRequest>
{
    public CompleteReportRequestValidation()
    {
        RuleFor(request => request.Version).GreaterThan(0)
            .WithMessage("Версия репорта должна быть больше нуля");
    }
}