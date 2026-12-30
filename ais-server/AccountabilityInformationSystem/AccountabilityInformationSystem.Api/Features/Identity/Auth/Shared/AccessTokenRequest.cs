namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <param name="SessionId">The id of the RefreshToken row; see <see cref="AccessSessions"/>.</param>
public sealed record AccessTokenRequest(string UserId, string Username, IEnumerable<string> Roles, string SessionId);
