using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class TakeReportRequestValidator : AbstractValidator<TakeReportRequest>
{
    public TakeReportRequestValidator()
    {
        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия репорта должна быть больше нуля");
    }
}