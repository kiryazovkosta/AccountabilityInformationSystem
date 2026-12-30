using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;

namespace AccountabilityInformationSystem.Api.Middleware;

/// <summary>
/// Answers 503 with Retry-After when the database could not be reached at all. The Azure SQL database pauses when nobody
/// uses it, and the first connection wakes it up. The client may repeat such a request, a session refresh included, so only
/// errors that happen before any command runs are listed; everything else stays a 500.
/// </summary>
public sealed class DatabaseUnavailableExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<DatabaseUnavailableExceptionHandler> logger) : IExceptionHandler
{
    internal const int RetryAfterSeconds = 10;

    /// <summary>Azure SQL: the database is not currently available (paused or resuming).</summary>
    private const int DatabaseNotAvailable = 40613;

    /// <summary>Severity of an error that ends or prevents the connection.</summary>
    private const byte ConnectionErrorClass = 20;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (!IsDatabaseUnavailable(exception))
        {
            return false;
        }

        logger.LogWarning(exception, "The database is not available; answering 503.");
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new()
            {
                Title = "Service Unavailable",
                Detail = "The server is starting. Please try again in a minute.",
                Status = StatusCodes.Status503ServiceUnavailable
            }
        });
    }

    internal static bool IsDatabaseUnavailable(Exception? exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                // Without a connection id the server was never reached. The error number differs per operating system.
                return sql.Number == DatabaseNotAvailable
                    || sql is { Class: ConnectionErrorClass } && sql.ClientConnectionId == Guid.Empty;
            }
        }

        return false;
    }
}
