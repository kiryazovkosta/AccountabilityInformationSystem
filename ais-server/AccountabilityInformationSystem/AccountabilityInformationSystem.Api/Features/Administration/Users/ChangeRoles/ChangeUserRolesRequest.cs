namespace AccountabilityInformationSystem.Api.Features.Administration.Users.ChangeRoles;

/// <param name="Roles">All roles the user has afterwards; the others are taken away.</param>
public sealed record ChangeUserRolesRequest(IReadOnlyList<string> Roles)
{
    /// <summary>Set from the route, never from the body.</summary>
    [Newtonsoft.Json.JsonIgnore]
    public string UserId { get; init; } = string.Empty;
}
