using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class CreateReportRequestValidator : AbstractValidator<CreateReportRequest>
{
    public CreateReportRequestValidator()
    {
        RuleFor(request => request.Content)
            .NotEmpty()
            .WithMessage("Введите описание репорта");

        RuleFor(request => request.ReproductionSteps)
            .NotEmpty()
            .WithMessage("Введите шаги воспроизведения");
    }
}