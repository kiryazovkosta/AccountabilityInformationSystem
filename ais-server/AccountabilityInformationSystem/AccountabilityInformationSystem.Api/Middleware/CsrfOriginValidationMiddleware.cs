using AccountabilityInformationSystem.Api.Settings;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.Api.Middleware;

/// <summary>
/// Blocks cross-site request forgery (AIS-002). The auth cookies are SameSite=None because the
/// client runs on another site, so the browser sends them with requests started by any page.
/// For every state-changing request (POST, PUT, PATCH, DELETE) the browser's Origin header must
/// name the client (a CORS allowed origin) or the API itself; anything else, including the
/// "null" origin, gets 403 before authentication or the endpoint runs.
/// Requests without an Origin header are not from a cross-site page: browsers always send it
/// on cross-origin unsafe requests and pages cannot remove it. They are let through, so
/// non-browser clients (tests, tools, a future mobile app with bearer tokens) keep working.
/// </summary>
public sealed class CsrfOriginValidationMiddleware(RequestDelegate next, IOptions<CorsOptions> corsOptions)
{
    private readonly HashSet<string> _allowedOrigins = CsrfOriginPolicy.NormalizeAll(corsOptions.Value.AllowedOrigins);

    public async Task InvokeAsync(HttpContext context)
    {
        HttpRequest request = context.Request;
        string? origin = request.Headers.Origin.Count > 0 ? request.Headers.Origin.ToString() : null;
        string requestOrigin = $"{request.Scheme}://{request.Host}";

        if (!CsrfOriginPolicy.IsAllowed(request.Method, origin, requestOrigin, _allowedOrigins))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await Results.Problem(
                    title: "Forbidden",
                    detail: "Cross-site request blocked: the request origin is not allowed.",
                    statusCode: StatusCodes.Status403Forbidden)
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }
}

/// <summary>The decision behind <see cref="CsrfOriginValidationMiddleware"/>, kept pure for unit tests.</summary>
public static class CsrfOriginPolicy
{
    public static bool IsAllowed(string method, string? origin, string requestOrigin, IReadOnlySet<string> allowedOrigins)
    {
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method))
        {
            return true;
        }

        if (origin is null)
        {
            return true;
        }

        string? normalized = Normalize(origin);
        if (normalized is null)
        {
            // "null", several values, or not an absolute http(s) origin.
            return false;
        }

        return allowedOrigins.Contains(normalized)
            || string.Equals(normalized, Normalize(requestOrigin), StringComparison.Ordinal);
    }

    public static HashSet<string> NormalizeAll(IEnumerable<string>? origins) =>
        [.. (origins ?? []).Select(Normalize).OfType<string>()];

    /// <summary>scheme://host[:port] in lower case, default ports removed; null when not a valid origin.</summary>
    public static string? Normalize(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin) || origin.Contains(',', StringComparison.Ordinal))
        {
            return null;
        }

        if (!Uri.TryCreate(origin.Trim().TrimEnd('/'), UriKind.Absolute, out Uri? uri)
            || uri.Scheme is not ("https" or "http")
            || uri.AbsolutePath != "/"
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        return uri.IsDefaultPort
            ? $"{uri.Scheme}://{uri.Host}".ToLowerInvariant()
            : $"{uri.Scheme}://{uri.Host}:{uri.Port}".ToLowerInvariant();
    }
}
