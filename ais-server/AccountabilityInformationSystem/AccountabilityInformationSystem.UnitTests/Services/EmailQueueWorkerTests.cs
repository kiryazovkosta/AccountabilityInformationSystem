using System.Collections.Concurrent;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AccountabilityInformationSystem.UnitTests.Services;

public sealed class EmailQueueWorkerTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly EmailQueue _queue = new(NullLogger<EmailQueue>.Instance);
    private readonly RecordingProcessor _processor = new();

    [Fact]
    public async Task AnEmailThatFails_IsTriedAgain_AndDoesNotStopTheNextOne()
    {
        _processor.Fail["bad"] = int.MaxValue;
        _processor.Fail["slow database"] = 1;
        await RunAsync(new EmailJob.PasswordReset("bad"), new EmailJob.PasswordReset("slow database"), new EmailJob.PasswordReset("good"));

        Assert.Equal(["bad", "bad", "bad", "slow database", "slow database", "good"], _processor.Seen);
        Assert.Equal(0, _queue.Pending);
    }

    [Fact]
    public void AFullQueue_DropsTheEmail_InsteadOfWaiting()
    {
        for (int i = 0; i < EmailQueue.Capacity; i++)
        {
            Assert.True(_queue.TryEnqueue(new EmailJob.PasswordReset("u")));
        }

        Assert.False(_queue.TryEnqueue(new EmailJob.PasswordReset("one too many")));
        Assert.Equal(EmailQueue.Capacity, _queue.Pending);
    }

    private async Task RunAsync(params EmailJob[] jobs)
    {
        await using ServiceProvider services = new ServiceCollection()
            .AddScoped<IEmailJobProcessor>(_ => _processor)
            .BuildServiceProvider();
        using EmailQueueWorker worker = new(
            _queue, services.GetRequiredService<IServiceScopeFactory>(), _time, NullLogger<EmailQueueWorker>.Instance);
        await worker.StartAsync(TestContext.Current.CancellationToken);
        foreach (EmailJob job in jobs)
        {
            _queue.TryEnqueue(job);
        }

        for (int i = 0; _queue.Pending > 0 && i < 1000; i++)
        {
            _time.Advance(EmailQueueWorker.RetryDelay);
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    private sealed class RecordingProcessor : IEmailJobProcessor
    {
        private readonly ConcurrentQueue<string> _seen = new();

        public Dictionary<string, int> Fail { get; } = [];

        public IEnumerable<string> Seen => _seen;

        public Task ProcessAsync(EmailJob job, CancellationToken cancellationToken)
        {
            string name = ((EmailJob.PasswordReset)job).Username;
            _seen.Enqueue(name);
            if (Fail.TryGetValue(name, out int left) && left > 0)
            {
                Fail[name] = left - 1;
                throw new InvalidOperationException("The database is asleep.");
            }

            return Task.CompletedTask;
        }
    }
}
