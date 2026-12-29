using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <summary>
/// The one password policy: Identity enforces it and the validators explain it, so a user never gets two
/// different answers. The client mirrors it in ais-client/src/app/shared/validation/password.ts.
/// </summary>
internal static class PasswordPolicy
{
    public const int MinimumLength = 8;

    public static void Apply(PasswordOptions options)
    {
        options.RequiredLength = MinimumLength;
        options.RequireDigit = true;
        options.RequireLowercase = true;
        options.RequireUppercase = true;
        options.RequireNonAlphanumeric = true;
    }

    /// <summary>
    /// Same checks as Identity's PasswordValidator (ASCII letters and digits; anything else is a symbol).
    /// An empty password is left to the validator's own NotEmpty rule.
    /// </summary>
    public static IRuleBuilderOptions<T, string> MustFollowPasswordPolicy<T>(this IRuleBuilder<T, string> rule, string label = "Password") => rule
        .Must(password => string.IsNullOrEmpty(password) || password.Length >= MinimumLength)
        .WithMessage($"{label} must be at least {MinimumLength} characters long.")
        .Must(password => string.IsNullOrEmpty(password) || password.Any(char.IsAsciiLetterUpper))
        .WithMessage($"{label} must contain an uppercase letter.")
        .Must(password => string.IsNullOrEmpty(password) || password.Any(char.IsAsciiLetterLower))
        .WithMessage($"{label} must contain a lowercase letter.")
        .Must(password => string.IsNullOrEmpty(password) || password.Any(char.IsAsciiDigit))
        .WithMessage($"{label} must contain a digit.")
        .Must(password => string.IsNullOrEmpty(password) || password.Any(c => !char.IsAsciiLetterOrDigit(c)))
        .WithMessage($"{label} must contain a symbol.");
}
