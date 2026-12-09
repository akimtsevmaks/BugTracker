using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class CompleteReportRequestValidator : AbstractValidator<CompleteReportRequest>
{
    public CompleteReportRequestValidator()
    {
        RuleFor(request => request.Version).GreaterThan(0)
            .WithMessage("Версия репорта должна быть больше нуля");
    }
}