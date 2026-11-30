using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Введите новый пароль")
            .Length(8, 128).WithMessage("Пароль должен содержать от 8 до 128 символов");
    }
}