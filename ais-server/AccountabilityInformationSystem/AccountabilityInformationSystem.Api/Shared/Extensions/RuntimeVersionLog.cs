using System.Reflection;
using System.Runtime.InteropServices;

namespace AccountabilityInformationSystem.Api.Shared.Extensions;

/// <summary>
/// AIS-101: the App Service brings its own .NET runtime, so the version in the project says nothing about the security
/// fixes that are really installed. One line at the start shows it; compare it with
/// https://dotnet.microsoft.com/download/dotnet/10.0.
/// </summary>
public static partial class RuntimeVersionLog
{
    public static void LogRuntimeVersion(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        LogVersion(app.Logger, RuntimeInformation.FrameworkDescription, AspNetCoreVersion, RuntimeInformation.OSDescription);
    }

    /// <summary>Such as "10.0.16", without the commit after the plus sign.</summary>
    public static string AspNetCoreVersion { get; } =
        typeof(WebApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? "unknown";

    [LoggerMessage(EventId = 10100, Level = LogLevel.Information, Message = "Running on {Runtime}, ASP.NET Core {AspNetCoreVersion}, {OperatingSystem}.")]
    private static partial void LogVersion(ILogger logger, string runtime, string aspNetCoreVersion, string operatingSystem);
}
