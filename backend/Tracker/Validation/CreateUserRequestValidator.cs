using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(request => request.Login).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Логин обязателен")
            .Must(x => x!.Trim().Length >= 6).WithMessage("Логин должен содержать минимум 6 символов")
            .Must(x => x!.Trim().Length <= 64).WithMessage("Логин не более 64 символов")
            .Must(x => x!.Trim().All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.'))
            .WithMessage("В логине разрешены только буквы, цифры, точка, дефис и подчеркивание");

        RuleFor(request => request.DisplayName).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Имя пользователя обязательно")
            .Must(x => x!.Trim().Length <= 128).WithMessage("Имя пользователя не более 128 символов");

        RuleFor(request => request.Password).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Пароль обязателен")
            .Length(8, 128).WithMessage("Пароль должен содержать от 8 до 128 символов");
    }
}