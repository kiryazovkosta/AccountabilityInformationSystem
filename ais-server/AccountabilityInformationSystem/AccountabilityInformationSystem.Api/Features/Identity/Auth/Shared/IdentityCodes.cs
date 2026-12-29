using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <summary>Email confirmation and password reset codes travel Base64Url-encoded in links.</summary>
internal static class IdentityCodes
{
    /// <summary>Same code and text as Identity's own answer for a wrong token.</summary>
    public const string InvalidTokenCode = "InvalidToken";
    public const string InvalidTokenMessage = "Invalid token.";

    public static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    /// <summary>Decodes <paramref name="code"/>; false for anything that is not valid Base64Url.</summary>
    public static bool TryDecode(string? code, out string token)
    {
        token = string.Empty;
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
