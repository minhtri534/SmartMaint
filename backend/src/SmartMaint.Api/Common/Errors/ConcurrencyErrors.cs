namespace SmartMaint.Api.Common.Errors;

/// <summary>Someone else changed the record after this user read it.</summary>
public static class ConcurrencyErrors
{
    public const string ChangedCode = "data.changed";
    public const string ChangedMessage = "Someone else just changed this. Reload the page to see it, then try again.";

    public static AppException Changed() => new(ErrorKind.Conflict, ChangedCode, ChangedMessage);
}
