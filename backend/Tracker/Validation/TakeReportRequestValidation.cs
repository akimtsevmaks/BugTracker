using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class TakeReportRequestValidation : AbstractValidator<TakeReportRequest>
{
    public TakeReportRequestValidation()
    {
        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия репорта должна быть больше нуля");
    }
}