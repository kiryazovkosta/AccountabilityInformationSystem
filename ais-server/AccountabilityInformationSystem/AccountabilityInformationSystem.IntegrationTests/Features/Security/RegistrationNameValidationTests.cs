using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

// AIS-008: the probe registered FirstName "<a href='https://evil.example'>Click</a>" and got 201.
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class RegistrationNameValidationTests(AisAuthWebApplicationFactory factory)
{
    [Theory]
    [InlineData("<a href='https://evil.example'>Click</a>", "Doe")]
    [InlineData("John", "<img src=x onerror=alert(1)>")]
    public async Task Register_ShouldReturnBadRequest_ForMarkupInAName(string firstName, string lastName)
    {
        // Act
        HttpResponseMessage response = await RegisterAsync($"html{Guid.NewGuid():N}"[..20], firstName, lastName);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Anna-Maria", "O'Brien")]
    [InlineData("Иван", "Петров")]
    public async Task Register_ShouldAcceptRealNames(string firstName, string lastName)
    {
        // Act
        HttpResponseMessage response = await RegisterAsync($"name{Guid.NewGuid():N}"[..20], firstName, lastName);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private Task<HttpResponseMessage> RegisterAsync(string username, string firstName, string lastName) =>
        factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = firstName,
                LastName = lastName,
                Password = "K0st@123!",
                ConfirmPassword = "K0st@123!",
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);
}
