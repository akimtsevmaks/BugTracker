using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class ListReportsRequestValidator : AbstractValidator<ListReportsRequest>
{
    public ListReportsRequestValidator()
    {
        RuleFor(request => request.Offset)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Смещение должно быть не меньше нуля");

        RuleFor(request => request.Limit)
            .GreaterThan(0)
            .WithMessage("Размер страницы должен быть больше нуля");
    }
}