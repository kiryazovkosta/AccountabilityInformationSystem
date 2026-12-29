using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Middleware;

/// <summary>
/// Turns a unique-index violation into 409 Conflict. Create handlers check for duplicates first,
/// but two parallel requests can both pass that check; the index then stops the second insert and
/// the caller gets the same answer as for a duplicate the check caught.
/// </summary>
public sealed class UniqueConstraintExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    /// <summary>SQL Server: 2601 duplicate key in a unique index, 2627 unique or primary key constraint.</summary>
    private static readonly HashSet<int> UniqueViolationNumbers = [2601, 2627];

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (!IsUniqueViolation(exception))
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new()
            {
                Title = "Conflict",
                Detail = "A record with the same value already exists.",
                Status = StatusCodes.Status409Conflict
            }
        });
    }

    internal static bool IsUniqueViolation(Exception? exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateException { InnerException: SqlException sql } && UniqueViolationNumbers.Contains(sql.Number))
            {
                return true;
            }
        }

        return false;
    }
}
