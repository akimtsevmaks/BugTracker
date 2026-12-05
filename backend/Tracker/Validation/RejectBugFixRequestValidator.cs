using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class RejectBugFixRequestValidator : AbstractValidator<RejectBugFixRequest>
{
    public RejectBugFixRequestValidator()
    {
        RuleFor(request => request.Reason)
            .NotEmpty()
            .WithMessage("Напишите причину возврата");

        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия бага должна быть больше нуля");
    }
}