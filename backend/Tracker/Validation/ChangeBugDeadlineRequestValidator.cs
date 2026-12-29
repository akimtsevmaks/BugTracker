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

        RuleFor(request => request.Deadline)
            .Must(date => date is null || date >= DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Asia/Tomsk")))
            .WithMessage("Дедлайн не может быть в прошлом");

        RuleFor(request => request.Reason)
            .NotEmpty()
            .WithMessage("Укажите основание дедлайна");

        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия бага должна быть больше нуля");
    }
}