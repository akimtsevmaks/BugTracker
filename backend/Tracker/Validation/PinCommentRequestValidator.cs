using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class PinCommentRequestValidator : AbstractValidator<PinCommentRequest>
{
    public PinCommentRequestValidator()
    {
        RuleFor(request => request.Pinned)
            .NotNull()
            .WithMessage("Укажите состояние закрепления");
    }
}