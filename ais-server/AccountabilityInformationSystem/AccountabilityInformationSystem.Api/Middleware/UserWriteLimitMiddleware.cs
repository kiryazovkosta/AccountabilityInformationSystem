using System.Threading.RateLimiting;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using AccountabilityInformationSystem.Api.Shared.RateLimiting;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.Api.Middleware;

/// <summary>
/// AIS-071: limits the changes one signed-in user can make per minute, whatever address they come from. Runs after
/// authentication; the limits per address for signing in (AIS-004) run before it. Reading is not limited.
/// </summary>
public sealed class UserWriteLimitMiddleware : IDisposable
{
    private readonly RequestDelegate _next;
    private readonly PartitionedRateLimiter<string> _limiter;

    public UserWriteLimitMiddleware(RequestDelegate next, IOptions<UserLimitsOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _next = next;
        UserLimitsOptions limits = options.Value;
        _limiter = PartitionedRateLimiter.Create<string, string>(userId => RateLimitPartition.GetFixedWindowLimiter(
            userId,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limits.WritePermitLimit,
                Window = TimeSpan.FromSeconds(limits.WriteWindowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string? userId = context.User.GetIdentityId();
        if (userId is null || !IsWrite(context.Request.Method))
        {
            await _next(context);
            return;
        }

        using RateLimitLease lease = _limiter.AttemptAcquire(userId);
        if (lease.IsAcquired)
        {
            await _next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await AuthRateLimiting.WriteRejectionAsync(context.Response, lease, context.RequestAborted);
    }

    public void Dispose() => _limiter.Dispose();

    private static bool IsWrite(string method) =>
        HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
}
