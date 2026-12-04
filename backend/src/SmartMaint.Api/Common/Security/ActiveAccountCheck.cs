using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Common.Security;

/// <summary>
/// Step 5 after Review 2 (security): a token stays valid for Jwt:AccessTokenMinutes (480), so a deactivated account
/// could go on calling the API with the token it already had. Every signed-in request now checks that the account
/// still exists and is active (one look-up by primary key). The realtime socket already ends such sessions (01/12).
/// </summary>
public static class ActiveAccountCheck
{
    /// <summary>Set on the request when the token belongs to an account that is no longer active.</summary>
    public const string RejectedItem = "smartmaint.account_not_active";

    public static async Task<bool> IsActiveAsync(AppDbContext db, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (!long.TryParse(principal.FindFirstValue(AppClaims.UserId), out var id))
        {
            return false;
        }

        return await db.Accounts.AsNoTracking().AnyAsync(a => a.Id == id && a.Status == UserStatus.Active, cancellationToken);
    }
}
