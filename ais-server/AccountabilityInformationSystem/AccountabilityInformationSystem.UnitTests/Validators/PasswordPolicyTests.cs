using AccountabilityInformationSystem.Api.Features.Identity.Auth.ChangePassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ResetPassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.UnitTests.Validators;

/// <summary>AIS-036: the validators and Identity must accept and reject the same passwords.</summary>
public sealed class PasswordPolicyTests
{
    private sealed record Holder(string Password);

    private sealed class HolderValidator : AbstractValidator<Holder>
    {
        public HolderValidator() => RuleFor(x => x.Password).MustFollowPasswordPolicy();
    }

    [Theory]
    [InlineData("Abcde1!", "at least 8 characters")]
    [InlineData("abcdef1!", "an uppercase letter")]
    [InlineData("ABCDEF1!", "a lowercase letter")]
    [InlineData("Abcdefg!", "a digit")]
    [InlineData("Abcdefg1", "a symbol")]
    public void WeakPassword_IsRejectedWithItsReason(string password, string reason)
    {
        string message = Assert.Single(new HolderValidator().Validate(new Holder(password)).Errors).ErrorMessage;

        Assert.Contains(reason, message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Abcde1!")]
    [InlineData("abcdef1!")]
    [InlineData("ABCDEF1!")]
    [InlineData("Abcdefg!")]
    [InlineData("Abcdefg1")]
    [InlineData("Abcdef1!")]
    [InlineData("Abc def1")]
    [InlineData("Парола1!")]
    [InlineData("Aпарола1")]
    [InlineData("Aaпарол1")]
    public async Task ValidatorAndIdentity_AgreeOnEveryPassword(string password)
    {
        IdentityOptions options = new();
        PasswordPolicy.Apply(options.Password);
        using FakeManager manager = new(options);

        IdentityResult identity = await new PasswordValidator<IdentityUser>().ValidateAsync(manager, new IdentityUser(), password);

        Assert.Equal(identity.Succeeded, new HolderValidator().Validate(new Holder(password)).IsValid);
    }

    [Fact]
    public void RegisterResetAndChange_AllUseThePolicy()
    {
        const string weak = "abcdefg";
        Assert.Contains(
            new RegisterUserRequestValidator().Validate(new RegisterUserRequest { Password = weak, ConfirmPassword = weak, Enable2Fa = false }).Errors,
            e => e.ErrorMessage == "Password must be at least 8 characters long.");
        Assert.Contains(
            new ResetPasswordRequestValidator().Validate(new ResetPasswordRequest { NewPassword = weak, ConfirmPassword = weak }).Errors,
            e => e.ErrorMessage == "New password must be at least 8 characters long.");
        Assert.Contains(
            new ChangePasswordRequestValidator().Validate(new ChangePasswordRequest("x", weak, weak, null)).Errors,
            e => e.ErrorMessage == "New password must be at least 8 characters long.");
    }

    private sealed class NoStore : IUserStore<IdentityUser>
    {
        public void Dispose() { }
        public Task<IdentityResult> CreateAsync(IdentityUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IdentityResult> DeleteAsync(IdentityUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IdentityUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IdentityUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string?> GetNormalizedUserNameAsync(IdentityUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> GetUserIdAsync(IdentityUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string?> GetUserNameAsync(IdentityUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task SetNormalizedUserNameAsync(IdentityUser user, string? normalizedName, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task SetUserNameAsync(IdentityUser user, string? userName, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IdentityResult> UpdateAsync(IdentityUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FakeManager(IdentityOptions options) : UserManager<IdentityUser>(
        new NoStore(), Microsoft.Extensions.Options.Options.Create(options), new PasswordHasher<IdentityUser>(), [], [],
        new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<UserManager<IdentityUser>>.Instance);
}
