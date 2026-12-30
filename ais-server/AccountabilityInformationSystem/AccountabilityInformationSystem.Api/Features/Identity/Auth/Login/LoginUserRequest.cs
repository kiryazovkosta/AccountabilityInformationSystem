namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;

public sealed record LoginUserRequest
{
    public required string Username { get; init; }
    public required string Password { get; init; }
    public string? Code { get; init; }

    /// <summary>AIS-075: keep the user signed in after the browser is closed.</summary>
    public bool Remember { get; init; }
}
