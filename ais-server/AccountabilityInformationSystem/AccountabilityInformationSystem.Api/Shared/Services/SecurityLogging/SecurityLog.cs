namespace AccountabilityInformationSystem.Api.Shared.Services.SecurityLogging;

/// <summary>
/// AIS-068: one structured line for every security event, so an attack can be seen in Application Insights (filter on
/// "Security event"). Holds the user id and the client address; never a password, a code, a token or the text typed as
/// user name (people sometimes type their password there).
/// </summary>
public sealed partial class SecurityLog(ILogger<SecurityLog> logger, IHttpContextAccessor httpContextAccessor)
{
    public const string UnknownUser = "unknown";

    public void SignedIn(string userId) => Information("SignedIn", userId);

    public void SignInFailed(string? userId, string reason) => Warning("SignInFailed", userId, reason);

    public void AccountLocked(string userId) => Warning("AccountLocked", userId, "too many failed attempts");

    public void SecondFactorFailed(string userId, string reason) => Warning("SecondFactorFailed", userId, reason);

    public void TwoFactorEnabled(string userId) => Information("TwoFactorEnabled", userId);

    public void RecoveryCodeUsed(string userId) => Warning("RecoveryCodeUsed", userId, "new authenticator requested");

    public void PasswordChanged(string userId) => Information("PasswordChanged", userId);

    public void PasswordReset(string userId) => Warning("PasswordReset", userId, "by email link");

    public void RefreshTokenReused(string userId) => Warning("RefreshTokenReused", userId, "session ended");

    /// <summary>AIS-070: what an administrator did to which account.</summary>
    public void AdministratorAction(string administratorId, string action, string userId) =>
        LogAdministratorAction(logger, action, administratorId, userId, ClientAddress);

    private string ClientAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private void Information(string securityEvent, string userId) =>
        LogInformation(logger, securityEvent, userId, ClientAddress);

    private void Warning(string securityEvent, string? userId, string reason) =>
        LogWarning(logger, securityEvent, userId ?? UnknownUser, reason, ClientAddress);

    [LoggerMessage(EventId = 6800, Level = LogLevel.Information, Message = "Security event {SecurityEvent} for user {UserId} from {ClientAddress}.")]
    private static partial void LogInformation(ILogger logger, string securityEvent, string userId, string clientAddress);

    [LoggerMessage(EventId = 6801, Level = LogLevel.Warning, Message = "Security event {SecurityEvent} for user {UserId} ({Reason}) from {ClientAddress}.")]
    private static partial void LogWarning(ILogger logger, string securityEvent, string userId, string reason, string clientAddress);

    [LoggerMessage(EventId = 6802, Level = LogLevel.Warning, Message = "Security event AdministratorAction {Action} by {AdministratorId} on user {UserId} from {ClientAddress}.")]
    private static partial void LogAdministratorAction(ILogger logger, string action, string administratorId, string userId, string clientAddress);
}
