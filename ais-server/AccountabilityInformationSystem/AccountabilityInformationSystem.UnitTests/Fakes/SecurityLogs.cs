using System.Net;
using AccountabilityInformationSystem.Api.Shared.Services.SecurityLogging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AccountabilityInformationSystem.UnitTests.Fakes;

public static class SecurityLogs
{
    /// <summary>For tests that do not look at the log.</summary>
    public static SecurityLog None { get; } = new(NullLogger<SecurityLog>.Instance, new HttpContextAccessor());

    /// <summary>Writes every line to <paramref name="lines"/>; the client address is 203.0.113.7.</summary>
    public static SecurityLog WriteTo(List<string> lines)
    {
        DefaultHttpContext context = new();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        return new SecurityLog(new ListLogger(lines), new HttpContextAccessor { HttpContext = context });
    }

    private sealed class ListLogger(List<string> lines) : ILogger<SecurityLog>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            lines.Add($"{logLevel}: {formatter(state, exception)}");
    }
}
