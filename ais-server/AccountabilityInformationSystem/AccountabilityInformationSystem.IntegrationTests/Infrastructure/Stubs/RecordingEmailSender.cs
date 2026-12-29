using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity.UI.Services;

namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure.Stubs;

/// <summary>Keeps every email "sent", so tests can count them.</summary>
internal sealed class RecordingEmailSender : IEmailSender
{
    public ConcurrentQueue<string> Recipients { get; } = new();

    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        Recipients.Enqueue(email);
        return Task.CompletedTask;
    }

    public int CountFor(string email) => Recipients.Count(r => string.Equals(r, email, StringComparison.OrdinalIgnoreCase));
}
