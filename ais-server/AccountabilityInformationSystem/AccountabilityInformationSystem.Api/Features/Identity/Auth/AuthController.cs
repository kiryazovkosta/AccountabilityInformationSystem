// CSRF is checked for every unsafe request by CsrfOriginValidationMiddleware (AIS-002), not by the token of MVC.
#pragma warning disable S4502

using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ChangePassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ConfirmEmail;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ForgotPassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Logout;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Refresh;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ResendEmailConfirmation;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ResetPassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.NewDevice;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.SetupTwoFactor;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.VerifyTwoFactor;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using AccountabilityInformationSystem.Api.Shared.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth;

[Route("api/identity/auth")]
public sealed class AuthController(
    IAntiforgery antiforgery,
    IMessageBus bus) : ApiController
{

    [HttpPost("register")]
    [EnableRateLimiting(AuthRateLimiting.EmailPolicy)]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Register(
        RegisterUserRequest registerRequest,
        IValidator<RegisterUserRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(registerRequest, cancellationToken);
        Result result = await bus.InvokeAsync<Result>(registerRequest, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("login")]
    [EnableRateLimiting(AuthRateLimiting.CredentialPolicy)]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Login(
        LoginUserRequest request,
        IValidator<LoginUserRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        Result<LoginUserResponse> result = await bus.InvokeAsync<Result<LoginUserResponse>>(request, cancellationToken);
        return ToWebLoginResult(result, request.Remember);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        if (!HttpContext.Request.Cookies.TryGetValue("refreshToken", out string? refreshTokenValue) 
            || string.IsNullOrWhiteSpace(refreshTokenValue))
        {
            return Result.Failure(
                new Error(ErrorCodes.Unauthorized, "Refresh token missing."),
                ResultFailureType.Unauthorized)
                .ToActionResult();
        }

        RefreshTokenRequest request = new() { RefreshToken = refreshTokenValue };
        Result<AccessTokenResponse> result = await bus.InvokeAsync<Result<AccessTokenResponse>>(request, cancellationToken);
        if (result.IsSuccessWith(ResultSuccessType.Ok))
        {
            SetCookies(result.Value!);
            return NoContent();
        }

        return result.ToActionResult();
    }

    [HttpGet("confirm-email", Name = "ConfirmEmailRoute")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ConfirmEmail(string userId, string code, CancellationToken cancellationToken)
    {
        ConfirmEmailRequest request = new(userId, code);
        Result<ConfirmEmailResponse> result = await bus.InvokeAsync<Result<ConfirmEmailResponse>>(request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("2fa/setup")]
    [EnableRateLimiting(AuthRateLimiting.CredentialPolicy)]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> SetupTwoFactor(
        SetupTwoFactorRequest request,
        IValidator<SetupTwoFactorRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        Result<SetupTwoFactorResponse> result = await bus.InvokeAsync<Result<SetupTwoFactorResponse>>(request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("2fa/verify")]
    [EnableRateLimiting(AuthRateLimiting.CredentialPolicy)]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> VerifyTwoFactor(
        VerifyTwoFactorRequest request,
        IValidator<VerifyTwoFactorRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        Result<VerifyTwoFactorResponse> result = await bus.InvokeAsync<Result<VerifyTwoFactorResponse>>(request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("2fa/new-device")]
    [EnableRateLimiting(AuthRateLimiting.CredentialPolicy)]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> NewDevice(
        NewDeviceRequest request,
        IValidator<NewDeviceRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        Result<LoginUserResponse> result = await bus.InvokeAsync<Result<LoginUserResponse>>(request, cancellationToken);
        return ToWebLoginResult(result, remember: false);
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting(AuthRateLimiting.EmailPolicy)]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request,
        IValidator<ForgotPasswordRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        Result result = await bus.InvokeAsync<Result>(request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting(AuthRateLimiting.CredentialPolicy)]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request,
        IValidator<ResetPasswordRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        Result result = await bus.InvokeAsync<Result>(request, cancellationToken);
        return result.ToActionResult();
    }

    // AIS-019: POST with a JSON body, so the address does not end up in URL logs; always 204.
    [HttpPost("resend-email-confirmation", Name = "ResendEmailConfirmationRoute")]
    [EnableRateLimiting(AuthRateLimiting.EmailPolicy)]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ResendEmailConfirmation(
        [FromBody] ResendEmailConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        Result result = await bus.InvokeAsync<Result>(request, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("change-password")]
    [EnableRateLimiting(AuthRateLimiting.CredentialPolicy)]
    [Authorize]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request, 
        IValidator<ChangePasswordRequest> validator, 
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        HttpContext.Request.Cookies.TryGetValue("refreshToken", out string? currentRefreshToken);
        Result result = await bus.InvokeAsync<Result>(request with { CurrentRefreshToken = currentRefreshToken }, cancellationToken);
        return result.ToActionResult();
    }


    [HttpGet("csrf-token")]
    [AllowAnonymous]
    public IActionResult GetCsrfToken()
    {
        SetAntiforgeryToken();
        return NoContent();
    }

    // Anonymous on purpose: the session is identified by the refresh token cookie, and the
    // cookies must be cleared even when the access token has already expired.
    [HttpPost("logout")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        HttpContext.Request.Cookies.TryGetValue("refreshToken", out string? refreshTokenValue);
        Result result = await bus.InvokeAsync<Result>(new LogoutRequest(refreshTokenValue), cancellationToken);

        SetAccessTokenCookie("accessToken", string.Empty, -1440, HttpContext);
        SetAccessTokenCookie("refreshToken", string.Empty, -1440, HttpContext);
        SetAccessTokenCookie("XSRF-TOKEN", string.Empty, -1440, HttpContext);
        SetAccessTokenCookie(".AspNetCore.Antiforgery.AIS", string.Empty, -1440, HttpContext);

        return result.IsSuccess ? NoContent() : result.ToActionResult();
    }

    private void SetCookies(AccessTokenResponse token)
    {
        SetTokensInsideCookies(token, HttpContext);
        SetAntiforgeryToken();
    }

    private void SetTokensInsideCookies(AccessTokenResponse token, HttpContext context)
    {
        JwtAuthOptions jwt = context.RequestServices.GetRequiredService<IOptions<JwtAuthOptions>>().Value;

        // AIS-075: without "Remember me" the cookies have no expiry date, so the browser drops them when it is closed.
        int? accessTokenMinutes = token.Remember ? (int)AuthCookieLifetimes.AccessToken(jwt).TotalMinutes : null;
        int? refreshTokenMinutes = token.Remember ? (int)AuthCookieLifetimes.RefreshToken(jwt).TotalMinutes : null;
        SetAccessTokenCookie("accessToken", token.AccessToken, accessTokenMinutes, context);
        SetAccessTokenCookie("refreshToken", token.RefreshToken, refreshTokenMinutes, context);
    }

    private static void SetAccessTokenCookie(string name, string value, int? minutesExpires, HttpContext context)
    {
        DeleteUnpartitionedCookie(name, context);
        context.Response.Cookies.Append(name, value,
            new CookieOptions
            {
                Expires = minutesExpires is null ? null : DateTimeOffset.UtcNow.AddMinutes(minutesExpires.Value),
                HttpOnly = true,
                IsEssential = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                Path = "/",
                Extensions = { PartitionedCookie.Attribute }
            });
    }

    // AIS-064: browsers keep a cookie set before the Partitioned attribute next to the new one with the same name
    // and send both. Remove the old one first; browsers without partitioned cookies then store the new value.
    private static void DeleteUnpartitionedCookie(string name, HttpContext context)
    {
        if (context.Request.Cookies.ContainsKey(name))
        {
            context.Response.Cookies.Append(name, string.Empty,
                new CookieOptions
                {
                    Expires = DateTimeOffset.UnixEpoch,
                    HttpOnly = true,
                    IsEssential = true,
                    Secure = true,
                    SameSite = SameSiteMode.None,
                    Path = "/"
                });
        }
    }

    private void SetAntiforgeryToken()
    {
        AntiforgeryTokenSet? tokens = antiforgery.GetAndStoreTokens(HttpContext);
        if (tokens is not null)
        {
            DeleteUnpartitionedCookie("XSRF-TOKEN", HttpContext);
#pragma warning disable S3330 // The client has to read this cookie to send it back as a header; it is not a secret.
            HttpContext.Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken ?? string.Empty, new CookieOptions
            {
                HttpOnly = false,
                SameSite = SameSiteMode.None,
                Secure = true,
                IsEssential = true,
                Path = "/",
                Extensions = { PartitionedCookie.Attribute }
            });
#pragma warning restore S3330
        }
    }

    private IActionResult ToWebLoginResult(Result<LoginUserResponse> result, bool remember)
    {
        if (result.IsSuccessWith(ResultSuccessType.Ok) && result.Value?.AccessToken is not null)
        {
            SetCookies(new AccessTokenResponse(result.Value.AccessToken, result.Value.RefreshToken!, remember));
            return Ok(result.Value with { AccessToken = null, RefreshToken = null });
        }

        return result.ToActionResult();
    }
}
