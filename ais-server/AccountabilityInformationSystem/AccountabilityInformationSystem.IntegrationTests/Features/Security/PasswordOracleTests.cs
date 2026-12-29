using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.NewDevice;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-013: a failed sign-in never reveals whether the password was right.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class PasswordOracleTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";
    private const string WrongPassword = "Wr0ng@123!";

    public static TheoryData<string, string?> TwoFactorFailures => new()
    {
        { WrongPassword, null },
        { WrongPassword, "123456" },
        { Password, null },
        { Password, "" },
        { Password, "000000" },
    };

    [Theory]
    [MemberData(nameof(TwoFactorFailures))]
    public async Task Login_TwoFactorAccount_GivesOneAnswerForEveryFailure(string password, string? code)
    {
        HttpClient client = factory.CreateClient();
        string username = await RegisterAsync(client, enableTwoFactor: true);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = password, Code = code },
            TestContext.Current.CancellationToken);

        await AssertGenericFailureAsync(response, LoginUserRequestHandler.InvalidCredentialsMessage);
    }

    [Fact]
    public async Task Login_UnknownUser_GivesTheSameAnswer()
    {
        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = $"nobody_{Guid.NewGuid():N}"[..20], Password = Password },
            TestContext.Current.CancellationToken);

        await AssertGenericFailureAsync(response, LoginUserRequestHandler.InvalidCredentialsMessage);
    }

    [Fact]
    public async Task Login_RightPasswordWithoutCode_CountsTowardsLockout_LikeAWrongPassword()
    {
        HttpClient client = factory.CreateClient();
        string username = await RegisterAsync(client, enableTwoFactor: true);

        await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password },
            TestContext.Current.CancellationToken);

        Assert.Equal(1, await FailedCountAsync(username));
    }

    [Fact]
    public async Task NewDevice_AccountWithoutTwoFactor_GivesTheSameAnswerAsAWrongPassword()
    {
        HttpClient client = factory.CreateClient();
        string username = await RegisterAsync(client, enableTwoFactor: false);

        HttpResponseMessage rightPassword = await NewDeviceAsync(client, username, Password);
        HttpResponseMessage wrongPassword = await NewDeviceAsync(client, username, WrongPassword);

        await AssertGenericFailureAsync(rightPassword, NewDeviceRequestHandler.InvalidCredentialsMessage);
        await AssertGenericFailureAsync(wrongPassword, NewDeviceRequestHandler.InvalidCredentialsMessage);
        Assert.Equal(2, await FailedCountAsync(username));
    }

    [Fact]
    public async Task NewDevice_WrongRecoveryCode_GivesTheSameAnswerAsAWrongPassword()
    {
        HttpClient client = factory.CreateClient();
        string username = await RegisterAsync(client, enableTwoFactor: true);

        HttpResponseMessage response = await NewDeviceAsync(client, username, Password);

        await AssertGenericFailureAsync(response, NewDeviceRequestHandler.InvalidCredentialsMessage);
    }

    private static async Task AssertGenericFailureAsync(HttpResponseMessage response, string expectedDetail)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(expectedDetail, problem!.Detail);
    }

    private static Task<HttpResponseMessage> NewDeviceAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync(
            Routes.TwoFactor.NewDevice,
            new NewDeviceRequest { Username = username, Password = password, RecoveryCode = "ABCD1234EFGH" },
            TestContext.Current.CancellationToken);

    private async Task<int> FailedCountAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await userManager.FindByNameAsync(username))!;
        return await userManager.GetAccessFailedCountAsync(user);
    }

    private async Task<string> RegisterAsync(HttpClient client, bool enableTwoFactor)
    {
        string username = $"oracle_{Guid.NewGuid():N}"[..20];
        HttpResponseMessage register = await client.PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = "Password",
                LastName = "Oracle",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);
        register.EnsureSuccessStatusCode();

        if (enableTwoFactor)
        {
            using IServiceScope scope = factory.Services.CreateScope();
            UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            IdentityUser user = (await userManager.FindByNameAsync(username))!;
            await userManager.ResetAuthenticatorKeyAsync(user);
            await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
            await userManager.SetTwoFactorEnabledAsync(user, true);
        }

        return username;
    }
}
