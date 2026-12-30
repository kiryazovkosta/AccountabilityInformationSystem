using AccountabilityInformationSystem.Api.Shared.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AccountabilityInformationSystem.UnitTests.Services;

/// <summary>AIS-101</summary>
public sealed class RuntimeVersionLogTests
{
    [Fact]
    public async Task TheStart_LogsTheInstalledVersions()
    {
        ListProvider lines = new();
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders().AddProvider(lines);
        await using WebApplication app = builder.Build();

        app.LogRuntimeVersion();

        string line = Assert.Single(lines.Messages, m => m.StartsWith("Running on", StringComparison.Ordinal));
        Assert.Contains($".NET {Environment.Version}", line, StringComparison.Ordinal);
        Assert.Contains($"ASP.NET Core {RuntimeVersionLog.AspNetCoreVersion}", line, StringComparison.Ordinal);
        Assert.Matches(@"^10\.0\.\d+", RuntimeVersionLog.AspNetCoreVersion);
    }

    private sealed class ListProvider : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));

        public void Dispose()
        {
        }
    }
}
