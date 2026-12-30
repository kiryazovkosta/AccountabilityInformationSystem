using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Settings;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;

public sealed class TokenProvider(IOptions<JwtAuthOptions> options, TimeProvider timeProvider)
{
    private readonly JwtAuthOptions _jwtAuthOptions = options.Value;

    public AccessTokenResponse Create(AccessTokenRequest request)
    {
        return new AccessTokenResponse(
            GenerateAccessToken(request),
            GenerateRefreshToken());
    }


    private string GenerateAccessToken(AccessTokenRequest tokenRequest)
    {
        SymmetricSecurityKey securityKey = new(Encoding.UTF8.GetBytes(_jwtAuthOptions.Key));
        SigningCredentials credentials = new(securityKey, AccessTokenValidation.Algorithm);

        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, tokenRequest.UserId),
            new(JwtRegisteredClaimNames.Name, tokenRequest.Username),
            new(JwtRegisteredClaimNames.Sid, tokenRequest.SessionId),
            ..tokenRequest.Roles.Select(role => new Claim(ClaimTypes.Role, role))
        ];

        SecurityTokenDescriptor tokenDescriptor = new()
        {
            Subject = new ClaimsIdentity(claims),
            Expires = timeProvider.GetUtcNow().UtcDateTime.AddMinutes(_jwtAuthOptions.ExpirationInMinutes),
            SigningCredentials = credentials,
            Issuer = _jwtAuthOptions.Issuer,
            Audience = _jwtAuthOptions.Audience
        };

        JsonWebTokenHandler handler = new();
        string accessToken = handler.CreateToken(tokenDescriptor);
        return accessToken;
    }

    private static string GenerateRefreshToken()
    {
        byte[] randomBytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(randomBytes);
    }
}
