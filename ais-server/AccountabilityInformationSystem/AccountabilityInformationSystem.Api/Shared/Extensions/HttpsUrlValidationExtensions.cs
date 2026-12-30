using FluentValidation;

namespace AccountabilityInformationSystem.Api.Shared.Extensions;

public static class HttpsUrlValidationExtensions
{
    /// <summary>
    /// Accepts empty text or a complete https address (AIS-096), so that a value such as javascript:alert(1) never
    /// gets stored and later shown as a link or picture.
    /// </summary>
    public static IRuleBuilderOptions<T, string?> MustBeHttpsUrl<T>(this IRuleBuilder<T, string?> rule, string field) =>
        rule.Must(value => string.IsNullOrEmpty(value)
                || Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0)
            .WithMessage($"{field} must be an address that starts with https://.");
}
