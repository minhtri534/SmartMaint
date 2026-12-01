namespace SmartMaint.Api.Modules.Auth.Dtos;

/// <summary>
/// Sign in with the e-mail address (out-of-scope item 24, 01/12: accounts are e-mail only; the phone number is contact
/// information and no longer signs in). <see cref="Username"/> is the old field name, still read so an older mobile build
/// keeps working until it sends <see cref="Login"/>; either one holds the e-mail address.
/// </summary>
public sealed record LoginRequest(string? Login, string Password, string? Username = null)
{
    /// <summary>What the person typed: the e-mail address.</summary>
    public string Identifier => (string.IsNullOrWhiteSpace(Login) ? Username : Login)?.Trim() ?? string.Empty;
}
