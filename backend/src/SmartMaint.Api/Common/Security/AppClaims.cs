namespace SmartMaint.Api.Common.Security;

/// <summary>JWT claim names shared by the token issuer (Infrastructure) and readers (Api).</summary>
public static class AppClaims
{
    public const string UserId = "sub";
    public const string Username = "preferred_username";
    public const string Name = "name";
    public const string Role = "role";
    public const string PasswordChangeRequired = "pwd_change_required";

    /// <summary>Account.TokenVersion when the token was issued; a token without it counts as version 0.</summary>
    public const string TokenVersion = "token_version";
}
