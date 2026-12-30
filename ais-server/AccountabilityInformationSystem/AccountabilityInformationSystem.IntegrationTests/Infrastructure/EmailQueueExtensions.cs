using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure;

public static class EmailQueueExtensions
{
    /// <summary>Emails are sent after the answer (AIS-067); waits until none is left.</summary>
    public static async Task WaitForEmailsAsync(this IServiceProvider services)
    {
        EmailQueue queue = services.GetRequiredService<EmailQueue>();
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        while (queue.Pending > 0)
        {
            await Task.Delay(20, timeout.Token);
        }
    }
}
