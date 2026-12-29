namespace AccountabilityInformationSystem.Api.Shared.Extensions;

/// <summary>
/// AIS-015: the OpenAPI document and the Scalar UI describe every endpoint, so they are served only in
/// Development unless the setting <c>OpenApi:Enabled</c> (App Service: <c>OpenApi__Enabled</c>) turns them on.
/// </summary>
public static class OpenApiExposure
{
    public const string SettingKey = "OpenApi:Enabled";

    public static bool IsEnabled(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        return configuration.GetValue<bool?>(SettingKey) ?? environment.IsDevelopment();
    }
}
