using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(request => request.CurrentPassword)
            .NotEmpty().WithMessage("Введите текущий пароль")
            .MaximumLength(256).WithMessage("Текущий пароль не должен быть длиннее 256 символов");

        RuleFor(request => request.NewPassword)
            .NotEmpty().WithMessage("Введите новый пароль")
            .Length(8, 128).WithMessage("Новый пароль должен содержать от 8 до 128 символов");
    }
}