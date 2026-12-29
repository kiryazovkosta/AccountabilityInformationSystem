using System.Text;
using System.Text.Encodings.Web;
using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Settings;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

public sealed class PasswordResetEmailService(
    UserManager<IdentityUser> userManager,
    IEmailSender emailSender,
    IOptions<FrontendOptions> frontendOptions)
{
    private readonly FrontendOptions _frontendOptions = frontendOptions.Value;

    public async Task<Result> SendResetEmailAsync(IdentityUser identityUser, User user)
    {
        string code = await userManager.GeneratePasswordResetTokenAsync(identityUser);
        code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
        string callbackUrl = $"{_frontendOptions.HostName}{_frontendOptions.ResetPassword}?userId={identityUser.Id}&code={code}";
        string message = BuildMessage(user.FirstName, user.Username, callbackUrl);

        try
        {
            await emailSender.SendEmailAsync(identityUser.Email!, "AIS Password Reset", message);
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("smtp", ex.ToString()), ResultFailureType.BadRequest);
        }

        return Result.Success();
    }

    /// <summary>Builds the HTML body with every user-supplied value HTML-encoded (AIS-008).</summary>
    internal static string BuildMessage(string? firstName, string? username, string callbackUrl)
    {
        HtmlEncoder encoder = HtmlEncoder.Default;
        return @$"Hello {encoder.Encode(firstName ?? string.Empty)},<br/><br/>
We received a request to reset the password for your account with username: <strong>{encoder.Encode(username ?? string.Empty)}</strong>.<br/>
Please reset your password by clicking the following <strong><a href='{encoder.Encode(callbackUrl)}'>link</a></strong><br/><br/>
This link will expire shortly. If you did not request a password reset, you can safely ignore this email.<br/><br/>Regards,<br/>
The AIS Team";
    }
}
