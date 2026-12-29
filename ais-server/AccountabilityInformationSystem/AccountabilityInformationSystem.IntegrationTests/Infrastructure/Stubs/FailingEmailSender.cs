using Microsoft.AspNetCore.Identity.UI.Services;

namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure.Stubs;

internal sealed class FailingEmailSender : IEmailSender
{
    public const string SecretDetail = "smtp-relay.secret-host.example:587 rejected login for ais-mailer";

    public Task SendEmailAsync(string email, string subject, string htmlMessage) =>
        throw new InvalidOperationException(SecretDetail);
}
