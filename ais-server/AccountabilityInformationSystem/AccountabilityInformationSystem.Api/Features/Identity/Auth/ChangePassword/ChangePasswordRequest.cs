namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.ChangePassword;

public sealed record ChangePasswordRequest(string OldPassword, string NewPassword, string ConfirmPassword, string? Code)
{
    /// <summary>
    /// Refresh token of the device making the change, taken from its cookie by the controller; that session is
    /// kept while all others end (AIS-011). Never read from the request body.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    [Newtonsoft.Json.JsonIgnore]
    public string? CurrentRefreshToken { get; init; }
}
