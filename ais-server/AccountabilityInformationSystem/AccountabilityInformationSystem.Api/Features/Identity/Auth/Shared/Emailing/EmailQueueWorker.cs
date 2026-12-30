namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;

/// <summary>Sends the queued account emails one after another, each in its own service scope.</summary>
public sealed partial class EmailQueueWorker(
    EmailQueue queue,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<EmailQueueWorker> logger) : BackgroundService
{
    public const int MaxAttempts = 3;

    // The free database needs up to a minute to wake up, and the request that queued the email did not wait for it.
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (EmailJob job in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await SendAsync(job, stoppingToken);
            }
            finally
            {
                queue.MarkFinished();
            }
        }
    }

    private async Task SendAsync(EmailJob job, CancellationToken stoppingToken)
    {
        int attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IEmailJobProcessor>().ProcessAsync(job, stoppingToken);
                return;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // One bad email must not stop the ones after it.
                LogFailed(logger, ex, job.GetType().Name, attempt, MaxAttempts);
                if (attempt == MaxAttempts)
                {
                    return;
                }
            }

            await Task.Delay(RetryDelay, timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not process a {EmailKind} email (attempt {Attempt} of {MaxAttempts}).")]
    private static partial void LogFailed(ILogger logger, Exception exception, string emailKind, int attempt, int maxAttempts);
}
