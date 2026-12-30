using System.Text;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;

/// <summary>How access tokens are signed and checked, in one place so that both sides use the same algorithm.</summary>
public static class AccessTokenValidation
{
    public const string Algorithm = SecurityAlgorithms.HmacSha512;

    public static TokenValidationParameters CreateParameters(JwtAuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            RequireExpirationTime = true,

            // Only the algorithm TokenProvider signs with (AIS-039). Without this the token's own header chooses.
            ValidAlgorithms = [Algorithm],

            ValidIssuer = options.Issuer,
            ValidAudience = options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)),
            NameClaimType = JwtRegisteredClaimNames.Name
        };
    }

    /// <summary>
    /// AIS-066: a correctly signed token is accepted only while its session exists. Endpoints that anyone may call
    /// treat the caller as anonymous and skip the database query, so sign-in, refresh and the health check do not
    /// depend on an old cookie.
    /// </summary>
    public static async Task RequireActiveSessionAsync(TokenValidatedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        EndpointMetadataCollection? metadata = context.HttpContext.GetEndpoint()?.Metadata;
        if (metadata?.GetMetadata<IAuthorizeData>() is null || metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            context.NoResult();
            return;
        }

        JsonWebToken? token = context.SecurityToken as JsonWebToken;
        string? sessionId = token is not null && token.TryGetPayloadValue(JwtRegisteredClaimNames.Sid, out string sid) ? sid : null;
        AccessSessions sessions = context.HttpContext.RequestServices.GetRequiredService<AccessSessions>();
        if (!await sessions.IsActiveAsync(token?.Subject, sessionId, context.HttpContext.RequestAborted))
        {
            context.Fail("The session has ended.");
        }
    }
}
