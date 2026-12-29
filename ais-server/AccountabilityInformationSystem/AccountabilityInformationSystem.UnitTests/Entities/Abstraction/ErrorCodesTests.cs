using System.Reflection;
using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;

namespace AccountabilityInformationSystem.UnitTests.Entities.Abstraction;

public sealed class ErrorCodesTests
{
    [Fact]
    public void Values_AreTheOnesThatClientsReceive()
    {
        Dictionary<string, string> expected = new()
        {
            ["InvalidCredentials"] = "ErrorCodes.Unauthorized",
            ["LockedOut"] = "ErrorCodes.LockedOut",
            ["Forbidden"] = "ErrorCodes.Forbidden",
            ["EmailNotConfirmed"] = "ErrorCodes.EmailNotConfirmed",
            ["Unauthorized"] = "Unauthorized",
            ["InvalidToken"] = "InvalidToken",
            ["InvalidSort"] = "InvalidSort",
            ["InvalidFields"] = "InvalidFields",
        };

        Dictionary<string, string> actual = typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .ToDictionary(field => field.Name, field => (string)field.GetRawConstantValue()!);

        Assert.Equal(expected, actual);
    }
}
