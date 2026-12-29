using System.Text;
using AccountabilityInformationSystem.Api.Settings;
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
}
