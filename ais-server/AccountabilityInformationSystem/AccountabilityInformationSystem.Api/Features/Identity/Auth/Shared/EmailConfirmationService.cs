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

public sealed partial class EmailConfirmationService(
    UserManager<IdentityUser> userManager,
    IEmailSender emailSender,
    IOptions<FrontendOptions> frontendOptions,
    ILogger<EmailConfirmationService> logger)
{
    private readonly FrontendOptions _frontendOptions = frontendOptions.Value;

    public async Task<Result> SendConfirmationEmailAsync(
        IdentityUser identityUser,
        User user)
    {
        string code = await userManager.GenerateEmailConfirmationTokenAsync(identityUser);
        code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
        string callbackUrl = $"{_frontendOptions.HostName}{_frontendOptions.ConfirmEmail}?userId={identityUser.Id}&code={code}";
        string message = BuildMessage(user.FirstName, user.Username, callbackUrl);

        try
        {
            await emailSender.SendEmailAsync(identityUser.Email!, "AIS Registration confirmation", message);
        }
        catch (Exception ex)
        {
            // AIS-009: the exception (SMTP host, stack trace) goes to the log only, never to the client.
            LogSendFailed(logger, ex, identityUser.Id);
            return Result.Failure(
                new Error(EmailDelivery.ErrorCode, EmailDelivery.FailedMessage),
                ResultFailureType.InternalServerError);
        }

        return Result.Success();
    }

    /// <summary>
    /// Builds the HTML body. Every user-supplied value is HTML-encoded (AIS-008), so a name such as
    /// "&lt;a href=...&gt;" is shown as text instead of turning into a link in a real AIS email.
    /// </summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "Could not send the email for user {UserId}.")]
    private static partial void LogSendFailed(ILogger logger, Exception exception, string userId);

    internal static string BuildMessage(string? firstName, string? username, string callbackUrl)
    {
        HtmlEncoder encoder = HtmlEncoder.Default;
        return @$"Hello {encoder.Encode(firstName ?? string.Empty)},<br/><br/>
Thank you for registering with the Accountability Information System with username:<strong>{encoder.Encode(username ?? string.Empty)}</strong>.<br/>
Please confirm your email address by clicking the following <strong><a href='{encoder.Encode(callbackUrl)}'>link</a></strong><br/><br/>
If you did not create this account, you can safely ignore this email.<br/><br/>Regards,<br/>
The AIS Team";
    }
}
