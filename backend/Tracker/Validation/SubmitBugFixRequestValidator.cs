using FluentValidation;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class SubmitBugFixRequestValidator : AbstractValidator<SubmitBugFixRequest>
{
    public SubmitBugFixRequestValidator()
    {
        RuleFor(request => request.Links)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Добавьте хотя бы одну ссылку")
            .Must(links => links!.Length <= 20)
            .WithMessage("Можно добавить не больше 20 ссылок");

        RuleForEach(request => request.Links)
            .Must(link => Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var address) &&
                          (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps))
            .WithMessage("Введите полный адрес коммита или MR");

        RuleFor(request => request.Version)
            .GreaterThan(0)
            .WithMessage("Версия бага должна быть больше нуля");
    }
}