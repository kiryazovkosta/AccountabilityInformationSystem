using System.Globalization;
using System.Threading.RateLimiting;
using AccountabilityInformationSystem.Api.Settings;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AccountabilityInformationSystem.Api.Shared.RateLimiting;

/// <summary>
/// Per-IP rate limits for the anonymous sign-in endpoints (AIS-004). Account lockout stops guessing against one
/// account; these limits slow down guessing across many accounts and email flooding.
/// </summary>
public static class AuthRateLimiting
{
    /// <summary>Login, two-factor, new-device, password reset and change: anything that checks a secret.</summary>
    public const string CredentialPolicy = "auth-credentials";

    /// <summary>Register, forgot password and resend confirmation: anything that sends an email.</summary>
    public const string EmailPolicy = "auth-email";

    public const string RejectedMessage = "Too many requests. Please wait a moment and try again.";

    public static WebApplicationBuilder AddAuthRateLimiting(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<AuthProtectionOptions>(builder.Configuration.GetSection(AuthProtectionOptions.SectionName));
        AuthProtectionOptions options =
            builder.Configuration.GetSection(AuthProtectionOptions.SectionName).Get<AuthProtectionOptions>() ?? new AuthProtectionOptions();

        // Azure App Service puts the client address in X-Forwarded-For. Only the last entry, which the App Service
        // front end adds, is trusted (ForwardLimit = 1), so a client cannot pick its own rate-limit bucket.
        // When ASPNETCORE_FORWARDEDHEADERS_ENABLED=true the framework already does this, so it is not added twice.
        builder.Services.Configure<ForwardedHeadersOptions>(forwarded =>
        {
            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            forwarded.ForwardLimit = 1;
            forwarded.KnownIPNetworks.Clear();
            forwarded.KnownProxies.Clear();
        });

        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(CredentialPolicy, context =>
                FixedWindowPerClient(context, options.CredentialPermitLimit, options.CredentialWindowSeconds));
            limiter.AddPolicy(EmailPolicy, context =>
                FixedWindowPerClient(context, options.EmailPermitLimit, options.EmailWindowSeconds));
            limiter.OnRejected = (context, cancellationToken) =>
                WriteRejectionAsync(context.HttpContext.Response, context.Lease, cancellationToken);
        });

        return builder;
    }

    public static WebApplication UseClientAddressFromProxy(this WebApplication app)
    {
        if (!string.Equals(
                app.Configuration["ASPNETCORE_FORWARDEDHEADERS_ENABLED"],
                bool.TrueString,
                StringComparison.OrdinalIgnoreCase))
        {
            app.UseForwardedHeaders();
        }

        return app;
    }

    public static string GetPartitionKey(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private static RateLimitPartition<string> FixedWindowPerClient(HttpContext context, int permitLimit, int windowSeconds) =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetPartitionKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(windowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true
            });

    internal static async ValueTask WriteRejectionAsync(HttpResponse response, RateLimitLease lease, CancellationToken cancellationToken)
    {
        if (lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        ProblemDetails problem = new()
        {
            Type = "https://tools.ietf.org/html/rfc6585#section-4",
            Title = "Too Many Requests",
            Status = StatusCodes.Status429TooManyRequests,
            Detail = RejectedMessage
        };
        await response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", cancellationToken);
    }
}
