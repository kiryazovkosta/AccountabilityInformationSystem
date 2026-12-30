namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <param name="Remember">AIS-075: false when the browser should forget the cookies once it is closed.</param>
public sealed record AccessTokenResponse(string AccessToken, string RefreshToken, bool Remember = false);
