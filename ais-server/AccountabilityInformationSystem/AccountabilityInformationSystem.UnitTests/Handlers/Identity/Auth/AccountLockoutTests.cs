using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.NewDevice;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.VerifyTwoFactor;
using AccountabilityInformationSystem.UnitTests.Fakes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.UnitTests.Handlers.Identity.Auth;

// AIS-004: wrong passwords and codes count towards Identity's lockout.
public sealed class AccountLockoutTests
{
    private readonly EphemeralDataProtectionProvider _dataProtectionProvider = new();

    [Fact]
    public async Task CheckPasswordWithLockout_ShouldCountAWrongPassword()
    {
        // Arrange
        IdentityUser user = NewUser();
        using FakeUserManager userManager = PasswordIs("right");

        // Act
        CredentialCheckResult result = await userManager.CheckPasswordWithLockoutAsync(user, "wrong");

        // Assert
        Assert.Equal(CredentialCheckResult.Failed, result);
        Assert.Equal(1, userManager.FailedAttempts(user));
    }

    [Fact]
    public async Task CheckPasswordWithLockout_ShouldLockOut_OnTheFifthWrongPassword()
    {
        // Arrange
        IdentityUser user = NewUser();
        using FakeUserManager userManager = PasswordIs("right");
        for (int attempt = 0; attempt < 4; attempt++)
        {
            Assert.Equal(CredentialCheckResult.Failed, await userManager.CheckPasswordWithLockoutAsync(user, "wrong"));
        }

        // Act
        CredentialCheckResult result = await userManager.CheckPasswordWithLockoutAsync(user, "wrong");

        // Assert
        Assert.Equal(CredentialCheckResult.LockedOut, result);
        Assert.True(userManager.IsLocked(user));
    }

    [Fact]
    public async Task CheckPasswordWithLockout_ShouldRefuseTheRightPassword_WhileLockedOut()
    {
        // Arrange
        IdentityUser user = NewUser();
        bool passwordChecked = false;
        using FakeUserManager userManager = new()
        {
            CheckPasswordAsyncFunc = (_, _) =>
            {
                passwordChecked = true;
                return Task.FromResult(true);
            }
        };
        userManager.Lock(user);

        // Act
        CredentialCheckResult result = await userManager.CheckPasswordWithLockoutAsync(user, "right");

        // Assert
        Assert.Equal(CredentialCheckResult.LockedOut, result);
        Assert.False(passwordChecked);
    }

    [Fact]
    public async Task CheckPasswordWithLockout_ShouldNotResetTheCount_WhenThePasswordIsRight()
    {
        // Arrange: a second factor may still fail, so only a finished sign-in resets the count.
        IdentityUser user = NewUser();
        using FakeUserManager userManager = PasswordIs("right");
        await userManager.CheckPasswordWithLockoutAsync(user, "wrong");

        // Act
        CredentialCheckResult result = await userManager.CheckPasswordWithLockoutAsync(user, "right");

        // Assert
        Assert.Equal(CredentialCheckResult.Succeeded, result);
        Assert.Equal(1, userManager.FailedAttempts(user));
    }

    [Fact]
    public async Task CheckPasswordWithLockout_ShouldTurnLockoutOn_ForAnOlderAccount()
    {
        // Arrange
        IdentityUser user = NewUser();
        using FakeUserManager userManager = PasswordIs("right");
        userManager.DisableLockout(user);

        // Act
        await userManager.CheckPasswordWithLockoutAsync(user, "wrong");

        // Assert
        Assert.True(await userManager.GetLockoutEnabledAsync(user));
        Assert.Equal(1, userManager.FailedAttempts(user));
    }

    [Fact]
    public async Task ResetFailedAttempts_ShouldClearTheCount()
    {
        // Arrange
        IdentityUser user = NewUser();
        using FakeUserManager userManager = PasswordIs("right");
        await userManager.RecordFailedAttemptAsync(user);
        await userManager.RecordFailedAttemptAsync(user);

        // Act
        await userManager.ResetFailedAttemptsAsync(user);

        // Assert
        Assert.Equal(0, userManager.FailedAttempts(user));
    }

    [Fact]
    public async Task NewDevice_ShouldCountAWrongRecoveryCode()
    {
        // Arrange
        IdentityUser user = NewUser(twoFactor: true);
        using FakeUserManager userManager = PasswordIs("right", user);
        userManager.RedeemTwoFactorRecoveryCodeAsyncFunc = (_, _) => Task.FromResult(IdentityResult.Failed());
        NewDeviceRequestHandler handler = new(userManager, _dataProtectionProvider, SecurityLogs.None);

        // Act
        Result<LoginUserResponse> result = await handler.Handle(
            new NewDeviceRequest { Username = user.UserName!, Password = "right", RecoveryCode = "guess" },
            CancellationToken.None);

        // Assert
        Assert.Equal(ResultFailureType.Unauthorized, result.FailureType);
        Assert.Equal(1, userManager.FailedAttempts(user));
    }

    [Fact]
    public async Task NewDevice_ShouldReturnLockedOut_AfterTooManyWrongRecoveryCodes()
    {
        // Arrange
        IdentityUser user = NewUser(twoFactor: true);
        using FakeUserManager userManager = PasswordIs("right", user);
        userManager.RedeemTwoFactorRecoveryCodeAsyncFunc = (_, _) => Task.FromResult(IdentityResult.Failed());
        NewDeviceRequestHandler handler = new(userManager, _dataProtectionProvider, SecurityLogs.None);
        NewDeviceRequest request = new() { Username = user.UserName!, Password = "right", RecoveryCode = "guess" };
        for (int attempt = 0; attempt < 4; attempt++)
        {
            await handler.Handle(request, CancellationToken.None);
        }

        // Act
        Result<LoginUserResponse> result = await handler.Handle(request, CancellationToken.None);

        // Assert
        Assert.Equal(ResultFailureType.Unauthorized, result.FailureType);
        Assert.Contains(result.Errors, error => error.Message == AccountLockoutExtensions.LockedOutMessage);
        Assert.True(userManager.IsLocked(user));
    }

    [Fact]
    public async Task NewDevice_ShouldNotRedeemARecoveryCode_WhileLockedOut()
    {
        // Arrange
        IdentityUser user = NewUser(twoFactor: true);
        using FakeUserManager userManager = PasswordIs("right", user);
        bool redeemed = false;
        userManager.RedeemTwoFactorRecoveryCodeAsyncFunc = (_, _) =>
        {
            redeemed = true;
            return Task.FromResult(IdentityResult.Success);
        };
        userManager.Lock(user);
        NewDeviceRequestHandler handler = new(userManager, _dataProtectionProvider, SecurityLogs.None);

        // Act
        Result<LoginUserResponse> result = await handler.Handle(
            new NewDeviceRequest { Username = user.UserName!, Password = "right", RecoveryCode = "valid" },
            CancellationToken.None);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Contains(result.Errors, error => error.Message == AccountLockoutExtensions.LockedOutMessage);
        Assert.False(redeemed);
    }

    [Fact]
    public async Task NewDevice_ShouldResetTheCount_WhenItSucceeds()
    {
        // Arrange
        IdentityUser user = NewUser(twoFactor: true);
        using FakeUserManager userManager = PasswordIs("right", user);
        userManager.RedeemTwoFactorRecoveryCodeAsyncFunc = (_, _) => Task.FromResult(IdentityResult.Success);
        userManager.SetTwoFactorEnabledAsyncFunc = (_, _) => Task.FromResult(IdentityResult.Success);
        await userManager.RecordFailedAttemptAsync(user);
        NewDeviceRequestHandler handler = new(userManager, _dataProtectionProvider, SecurityLogs.None);

        // Act
        Result<LoginUserResponse> result = await handler.Handle(
            new NewDeviceRequest { Username = user.UserName!, Password = "right", RecoveryCode = "valid" },
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(0, userManager.FailedAttempts(user));
    }

    [Fact]
    public async Task VerifyTwoFactor_ShouldCountAWrongCode()
    {
        // Arrange
        IdentityUser user = NewUser();
        using FakeUserManager userManager = new()
        {
            FindByIdAsyncFunc = _ => Task.FromResult<IdentityUser?>(user),
            VerifyTwoFactorTokenAsyncFunc = (_, _, _) => Task.FromResult(false)
        };
        VerifyTwoFactorRequestHandler handler = new(userManager, _dataProtectionProvider, SecurityLogs.None);

        // Act
        Result<VerifyTwoFactorResponse> result = await handler.Handle(
            new VerifyTwoFactorRequest { SetupToken = CreateSetupToken(user.Id), Code = "000000" },
            CancellationToken.None);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(1, userManager.FailedAttempts(user));
    }

    [Fact]
    public async Task VerifyTwoFactor_ShouldNotCheckTheCode_WhileLockedOut()
    {
        // Arrange
        IdentityUser user = NewUser();
        bool codeChecked = false;
        using FakeUserManager userManager = new()
        {
            FindByIdAsyncFunc = _ => Task.FromResult<IdentityUser?>(user),
            VerifyTwoFactorTokenAsyncFunc = (_, _, _) =>
            {
                codeChecked = true;
                return Task.FromResult(true);
            }
        };
        userManager.Lock(user);
        VerifyTwoFactorRequestHandler handler = new(userManager, _dataProtectionProvider, SecurityLogs.None);

        // Act
        Result<VerifyTwoFactorResponse> result = await handler.Handle(
            new VerifyTwoFactorRequest { SetupToken = CreateSetupToken(user.Id), Code = "123456" },
            CancellationToken.None);

        // Assert
        Assert.Equal(ResultFailureType.Unauthorized, result.FailureType);
        Assert.Contains(result.Errors, error => error.Message == AccountLockoutExtensions.LockedOutMessage);
        Assert.False(codeChecked);
    }

    private static IdentityUser NewUser(bool twoFactor = false) =>
        new("lockout-user") { Id = $"user-{Guid.NewGuid():N}", TwoFactorEnabled = twoFactor };

    private static FakeUserManager PasswordIs(string password, IdentityUser? user = null) => new()
    {
        FindByNameAsyncFunc = _ => Task.FromResult(user),
        CheckPasswordAsyncFunc = (_, candidate) => Task.FromResult(candidate == password)
    };

    private string CreateSetupToken(string userId) =>
        _dataProtectionProvider.CreateProtector("TwoFactorSetupToken")
            .ToTimeLimitedDataProtector()
            .Protect(userId, TimeSpan.FromMinutes(10));
}
