using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ResetPassword;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Identity.Auth;

/// <summary>AIS-034: a code that is not valid Base64Url must give 400, not a 500 from FormatException.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class MalformedCodeTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    // "a" has an impossible Base64 length; "%%%" and "a b" hold characters outside the alphabet.
    public static TheoryData<string> BadCodes => ["a", "%%%", "a b", "abcde"];

    [Theory]
    [MemberData(nameof(BadCodes))]
    public async Task ConfirmEmail_WithMalformedCode_Returns400(string code)
    {
        string userId = await NewUserIdAsync();

        HttpResponseMessage response = await factory.CreateClient().GetAsync(
            $"/api/identity/auth/confirm-email?userId={Uri.EscapeDataString(userId)}&code={Uri.EscapeDataString(code)}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Invalid token.", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(BadCodes))]
    public async Task ResetPassword_WithMalformedCode_Returns400(string code)
    {
        string userId = await NewUserIdAsync();

        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.ResetPassword,
            new ResetPasswordRequest { UserId = userId, Code = code, NewPassword = "N3w@Passw0rd!", ConfirmPassword = "N3w@Passw0rd!" },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<string> NewUserIdAsync()
    {
        string username = $"badcode_{Guid.NewGuid():N}"[..20];
        await factory.CreateAuthenticatedClientWithout2FaAsync(username);
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        return (await users.FindByNameAsync(username))!.Id;
    }
}
