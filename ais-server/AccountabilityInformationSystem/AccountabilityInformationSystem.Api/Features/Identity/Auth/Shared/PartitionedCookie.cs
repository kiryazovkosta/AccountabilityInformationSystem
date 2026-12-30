namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <summary>
/// AIS-064: the client (www.elemiko.com) and the API (azurewebsites.net) are different sites, so the auth cookies are
/// third-party cookies. Safari blocks those unless they are Partitioned (from Safari and iOS 26.2). Such a cookie is only
/// sent when the API is called from the site where the user signed in. It needs SameSite=None and Secure.
/// </summary>
public static class PartitionedCookie
{
    public const string Attribute = "Partitioned";
}
