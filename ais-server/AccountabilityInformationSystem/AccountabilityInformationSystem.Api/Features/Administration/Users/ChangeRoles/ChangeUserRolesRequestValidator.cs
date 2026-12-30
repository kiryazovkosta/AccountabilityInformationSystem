using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using FluentValidation;

namespace AccountabilityInformationSystem.Api.Features.Administration.Users.ChangeRoles;

internal sealed class ChangeUserRolesRequestValidator : AbstractValidator<ChangeUserRolesRequest>
{
    private static readonly string[] KnownRoles = [Role.Admin, Role.FlowUser, Role.Member];

    public ChangeUserRolesRequestValidator()
    {
        RuleFor(x => x.Roles)
            .NotEmpty()
            .WithMessage("Choose at least one role. To stop a user from signing in, lock the account.");

        RuleForEach(x => x.Roles)
            .Must(role => KnownRoles.Contains(role, StringComparer.Ordinal))
            .WithMessage($"Use only these roles: {string.Join(", ", KnownRoles)}.");
    }
}
