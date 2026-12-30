using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.NewDevice;
using AccountabilityInformationSystem.UnitTests.Fakes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.UnitTests.Handlers.Identity.Auth;

/// <summary>AIS-067 and AIS-068: what a failed sign-in costs and what it leaves in the log.</summary>
public sealed class SecurityLogTests
{
    private const string TypedPassword = "typed-password-secret";
    private const string TypedCode = "typed-code-secret";
    private readonly List<string> _lines = [];

    [Fact]
    public async Task WrongPasswords_AreLoggedWithUserAndAddress_AndTheLockoutToo()
    {
        IdentityUser user = new("kosta") { Id = "u-1" };
        using FakeUserManager users = new()
        {
            FindByNameAsyncFunc = _ => Task.FromResult<IdentityUser?>(user),
            CheckPasswordAsyncFunc = (_, _) => Task.FromResult(false)
        };

        for (int attempt = 0; attempt < 5; attempt++)
        {
            await SignInAsync(users);
        }

        Assert.Equal(
            Enumerable.Repeat("Warning: Security event SignInFailed for user u-1 (wrong password) from 203.0.113.7.", 4)
                .Append("Warning: Security event AccountLocked for user u-1 (too many failed attempts) from 203.0.113.7."),
            _lines);
    }

    [Fact]
    public async Task AWrongRecoveryCode_IsLogged_WithoutTheCode()
    {
        IdentityUser user = new("kosta") { Id = "u-1", TwoFactorEnabled = true };
        using FakeUserManager users = new()
        {
            FindByNameAsyncFunc = _ => Task.FromResult<IdentityUser?>(user),
            CheckPasswordAsyncFunc = (_, _) => Task.FromResult(true),
            RedeemTwoFactorRecoveryCodeAsyncFunc = (_, _) => Task.FromResult(IdentityResult.Failed())
        };

        await SignInAsync(users);

        string line = Assert.Single(_lines);
        Assert.Contains("SecondFactorFailed for user u-1", line, StringComparison.Ordinal);
        Assert.DoesNotContain(TypedCode, line, StringComparison.Ordinal);
        Assert.DoesNotContain(TypedPassword, line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnknownUserName_IsNotWrittenToTheLog_AndCostsOnePasswordCheck()
    {
        CountingPasswordHasher hasher = new();
        using FakeUserManager users = new() { FindByNameAsyncFunc = _ => Task.FromResult<IdentityUser?>(null) };
        users.PasswordHasher = hasher;

        await SignInAsync(users);

        Assert.Equal(["Warning: Security event SignInFailed for user unknown (unknown user name) from 203.0.113.7."], _lines);
        Assert.Equal([TypedPassword], hasher.Verified);
    }

    [Fact]
    public void ThePasswordCheckOfAnUnknownUser_AlwaysFails()
    {
        using FakeUserManager users = new();

        Assert.Equal(CredentialCheckResult.Failed, users.CheckPasswordOfUnknownUser(string.Empty));
        Assert.Equal(CredentialCheckResult.Failed, users.CheckPasswordOfUnknownUser(TypedPassword));
    }

    private Task SignInAsync(FakeUserManager users) =>
        new NewDeviceRequestHandler(users, new EphemeralDataProtectionProvider(), SecurityLogs.WriteTo(_lines)).Handle(
            new NewDeviceRequest { Username = "typed-name", Password = TypedPassword, RecoveryCode = TypedCode },
            TestContext.Current.CancellationToken);

    private sealed class CountingPasswordHasher : PasswordHasher<IdentityUser>
    {
        public List<string> Verified { get; } = [];

        public override PasswordVerificationResult VerifyHashedPassword(IdentityUser user, string hashedPassword, string providedPassword)
        {
            Verified.Add(providedPassword);
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
