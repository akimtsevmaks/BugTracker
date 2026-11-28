using FluentValidation;
using JetBrains.Annotations;
using Tracker.DTOs;

namespace Tracker.Validation;

[UsedImplicitly]
public sealed class SignInRequestValidator : AbstractValidator<SignInRequest>
{
    public SignInRequestValidator()
    {
        RuleFor(r => r.Login).NotEmpty().WithMessage("Неверный логин или пароль");
        RuleFor(r => r.Password).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Неверный логин или пароль")
            .Length(1, 256).WithMessage("Неверный логин или пароль");
    }
}