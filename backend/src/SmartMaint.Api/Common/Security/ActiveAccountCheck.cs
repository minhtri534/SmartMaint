using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Common.Security;

/// <summary>Why a valid, unexpired token is still refused.</summary>
public enum TokenRefusal
{
    /// <summary>The token may be used.</summary>
    None,

    /// <summary>No account, or the account was deactivated after the token was issued.</summary>
    AccountDeactivated,

    /// <summary>The Administrator reset the password after the token was issued.</summary>
    PasswordReset,

    /// <summary>The user changed the password (on another device) after the token was issued.</summary>
    PasswordChanged,
}

/// <summary>
/// Step 5 after Review 2 (security, 04/12): a token stays valid for Jwt:AccessTokenMinutes (480). Every signed-in request
/// now checks, with one look-up by primary key, that the account is still active and that its password was not changed
/// or reset since the token was issued (Account.TokenVersion). The realtime socket goes through the same check.
/// </summary>
public static class ActiveAccountCheck
{
    /// <summary>The <see cref="TokenRefusal"/> put on the request for the 401 answer.</summary>
    public const string RefusalItem = "smartmaint.token_refusal";

    public static async Task<TokenRefusal> CheckAsync(AppDbContext db, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (!long.TryParse(principal.FindFirstValue(AppClaims.UserId), out var id))
        {
            return TokenRefusal.AccountDeactivated;
        }

        var account = await db.Accounts.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new { a.Status, a.TokenVersion, a.MustChangePassword })
            .SingleOrDefaultAsync(cancellationToken);
        if (account is null || account.Status != UserStatus.Active)
        {
            return TokenRefusal.AccountDeactivated;
        }

        // Tokens issued before this check existed have no version: they count as 0, so nobody is signed out by the update.
        var issuedWith = int.TryParse(principal.FindFirstValue(AppClaims.TokenVersion), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0;
        if (issuedWith == account.TokenVersion)
        {
            return TokenRefusal.None;
        }

        // A reset leaves "must change password" on; the user's own change clears it.
        return account.MustChangePassword ? TokenRefusal.PasswordReset : TokenRefusal.PasswordChanged;
    }
}
