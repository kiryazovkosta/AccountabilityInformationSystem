namespace AccountabilityInformationSystem.Api.Shared.Extensions;

/// <summary>
/// AIS-040: tells browsers to use HTTPS only for this host. Off in Development, because the browser would remember it
/// for localhost. Subdomains are not included: the API runs on a host name that Azure owns.
/// </summary>
public static class TransportSecurity
{
    public static readonly TimeSpan HstsMaxAge = TimeSpan.FromDays(365);

    public static WebApplicationBuilder AddTransportSecurity(this WebApplicationBuilder builder)
    {
        builder.Services.AddHsts(options =>
        {
            options.MaxAge = HstsMaxAge;
            options.IncludeSubDomains = false;
            options.Preload = false;
        });
        return builder;
    }

    /// <summary>Must run after the forwarded headers, which say that the original request used HTTPS.</summary>
    public static WebApplication UseStrictTransportSecurity(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        return app;
    }
}
