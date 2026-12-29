namespace AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;

/// <summary>
/// Codes of errors that are not about one input field. They are the keys of the "errors" object in the API's
/// problem responses, so clients can depend on them: do not change a value.
/// Errors about one input field use the name of that field as the code.
/// </summary>
public static class ErrorCodes
{
    public const string InvalidCredentials = "ErrorCodes.Unauthorized";
    public const string LockedOut = "ErrorCodes.LockedOut";
    public const string Forbidden = "ErrorCodes.Forbidden";

    /// <summary>The client's login page offers to resend the confirmation email when it gets this code.</summary>
    public const string EmailNotConfirmed = "ErrorCodes.EmailNotConfirmed";

    public const string Unauthorized = "Unauthorized";
    public const string InvalidToken = "InvalidToken";
    public const string InvalidSort = "InvalidSort";
    public const string InvalidFields = "InvalidFields";
}
