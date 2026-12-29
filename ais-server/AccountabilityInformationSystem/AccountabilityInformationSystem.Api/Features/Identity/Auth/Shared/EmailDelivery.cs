namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <summary>What the client is told when an email cannot be sent (AIS-009). Details are only logged.</summary>
public static class EmailDelivery
{
    public const string ErrorCode = "email";

    public const string FailedMessage = "We could not send the email right now. Please try again later.";
}
