using FluentValidation;
using Tracker.Data.Enums;
using Tracker.DTOs;

namespace Tracker.Validation;

public sealed class AddProjectMemberRequestValidator : AbstractValidator<AddProjectMemberRequest>
{
    public AddProjectMemberRequestValidator()
    {
        RuleFor(request => request.UserId)
            .Must(id => id.HasValue)
            .WithMessage("Выберите пользователя");

        RuleFor(request => request.Roles)
            .NotEmpty()
            .WithMessage("Выберите хотя бы одну роль");

        RuleForEach(request => request.Roles)
            .Must(role => role is nameof(ProjectRole.Developer) or nameof(ProjectRole.Tester) or nameof(ProjectRole.TeamLead))
            .WithMessage("Выбрана неизвестная роль");

    }
}