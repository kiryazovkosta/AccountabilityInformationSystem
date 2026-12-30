using System.Threading.Channels;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;

/// <summary>
/// Account emails waiting to be sent, kept in memory. If the app stops before one is sent, the user asks for it
/// again on the "Forgot password" or "Resend confirmation" page.
/// </summary>
public sealed partial class EmailQueue(ILogger<EmailQueue> logger)
{
    public const int Capacity = 1000;

    private readonly Channel<EmailJob> _jobs = Channel.CreateBounded<EmailJob>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });
    private int _pending;

    /// <summary>Emails that were queued and are not finished yet.</summary>
    public int Pending => Volatile.Read(ref _pending);

    /// <summary>Never waits. When the queue is full the email is dropped and logged.</summary>
    public bool TryEnqueue(EmailJob job)
    {
        ArgumentNullException.ThrowIfNull(job);

        Interlocked.Increment(ref _pending);
        if (_jobs.Writer.TryWrite(job))
        {
            return true;
        }

        MarkFinished();
        LogDropped(logger, job.GetType().Name);
        return false;
    }

    internal IAsyncEnumerable<EmailJob> ReadAllAsync(CancellationToken cancellationToken) =>
        _jobs.Reader.ReadAllAsync(cancellationToken);

    internal void MarkFinished() => Interlocked.Decrement(ref _pending);

    [LoggerMessage(Level = LogLevel.Error, Message = "The email queue is full; a {EmailKind} email was dropped.")]
    private static partial void LogDropped(ILogger logger, string emailKind);
}
