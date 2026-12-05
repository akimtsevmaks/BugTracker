using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class AcceptBugFixRequestValidator : AbstractValidator<AcceptBugFixRequest>
{
    public AcceptBugFixRequestValidator()
    {
        RuleFor(request => request.ReleaseUrl)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Введите ссылку на релиз")
            .Must(url => Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var address) &&
                         (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps))
            .WithMessage("Введите полный адрес релиза");

        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия бага должна быть больше нуля");
    }
}