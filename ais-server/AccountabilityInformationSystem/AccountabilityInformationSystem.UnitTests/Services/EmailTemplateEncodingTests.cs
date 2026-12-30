using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using FluentValidation.Results;

namespace AccountabilityInformationSystem.UnitTests.Services;

// AIS-008: names typed at registration must not become HTML in the confirmation and reset emails.
public sealed class EmailTemplateEncodingTests
{
    private const string Injected = "<a href='https://evil.example'>Click</a>";
    private const string CallbackUrl = "https://www.elemiko.com/auth/confirm-email?userId=u1&code=abc";

    public static TheoryData<string> Templates => ["confirmation", "reset", "already registered"];

    [Theory]
    [MemberData(nameof(Templates))]
    public void BuildMessage_ShouldEncodeMarkupInTheFirstName(string template)
    {
        // Act
        string message = Build(template, Injected, "johndoe", CallbackUrl);

        // Assert
        Assert.DoesNotContain("<a href='https://evil", message, StringComparison.Ordinal);
        Assert.Contains("&lt;a href=", message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void BuildMessage_ShouldEncodeMarkupInTheUsername(string template)
    {
        // Act
        string message = Build(template, "John", "<script>alert(1)</script>", CallbackUrl);

        // Assert
        Assert.DoesNotContain("<script>", message, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void BuildMessage_ShouldKeepOnlyTheRealLink(string template)
    {
        // Act
        string message = Build(template, Injected, "johndoe", CallbackUrl);

        // Assert
        Assert.Equal(1, CountOccurrences(message, "<a href="));
        Assert.Contains("https://www.elemiko.com/auth/confirm-email?userId=u1&amp;code=abc", message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void BuildMessage_ShouldNotBreakOutOfTheLinkAttribute(string template)
    {
        // Act
        string message = Build(template, "John", "johndoe", "https://www.elemiko.com/x?code=a' onmouseover='alert(1)");

        // Assert
        Assert.DoesNotContain("' onmouseover='", message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void BuildMessage_ShouldStillGreetCyrillicNamesReadably(string template)
    {
        // Act
        string message = Build(template, "Иван", "ivan", CallbackUrl);

        // Assert: HtmlEncoder emits numeric references for non-ASCII, which mail clients render as the letters.
        Assert.Contains("Hello &#x418;&#x432;&#x430;&#x43D;,", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("John")]
    [InlineData("Anna-Maria")]
    [InlineData("O'Brien")]
    [InlineData("D’Angelo")]
    [InlineData("Mary Jane")]
    [InlineData("St. John")]
    [InlineData("Иван")]
    [InlineData("José")]
    public async Task RegisterValidator_ShouldAcceptRealNames(string name)
    {
        // Act
        ValidationResult result = await new RegisterUserRequestValidator().ValidateAsync(
            ValidRequest() with { FirstName = name, MiddleName = name, LastName = name },
            CancellationToken.None);

        // Assert
        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(error => error.ErrorMessage)));
    }

    [Theory]
    [InlineData(Injected)]
    [InlineData("<b>John</b>")]
    [InlineData("John\"")]
    [InlineData("John & Co")]
    [InlineData("https://evil.example")]
    [InlineData("John2")]
    [InlineData("-John")]
    [InlineData("John\nDoe")]
    public async Task RegisterValidator_ShouldRejectNamesWithMarkupOrSymbols(string name)
    {
        // Arrange
        RegisterUserRequestValidator validator = new();

        // Act
        ValidationResult first = await validator.ValidateAsync(ValidRequest() with { FirstName = name }, CancellationToken.None);
        ValidationResult middle = await validator.ValidateAsync(ValidRequest() with { MiddleName = name }, CancellationToken.None);
        ValidationResult last = await validator.ValidateAsync(ValidRequest() with { LastName = name }, CancellationToken.None);

        // Assert
        Assert.Contains(nameof(RegisterUserRequest.FirstName), first.Errors.Select(error => error.PropertyName));
        Assert.Contains(nameof(RegisterUserRequest.MiddleName), middle.Errors.Select(error => error.PropertyName));
        Assert.Contains(nameof(RegisterUserRequest.LastName), last.Errors.Select(error => error.PropertyName));
    }

    [Fact]
    public async Task RegisterValidator_ShouldAllowAMissingMiddleName()
    {
        ValidationResult result = await new RegisterUserRequestValidator().ValidateAsync(
            ValidRequest() with { MiddleName = null }, CancellationToken.None);

        Assert.True(result.IsValid);
    }

    private static string Build(string template, string? firstName, string? username, string callbackUrl) =>
        template switch
        {
            "confirmation" => EmailConfirmationService.BuildMessage(firstName, username, callbackUrl),
            "already registered" => EmailConfirmationService.BuildAlreadyRegisteredMessage(firstName, username, callbackUrl),
            _ => PasswordResetEmailService.BuildMessage(firstName, username, callbackUrl)
        };

    private static RegisterUserRequest ValidRequest() => new()
    {
        Username = "johndoe",
        Email = "john@example.com",
        FirstName = "John",
        LastName = "Doe",
        Password = "P@ssw0rd",
        ConfirmPassword = "P@ssw0rd",
        Enable2Fa = false
    };

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        for (int index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + 1, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
