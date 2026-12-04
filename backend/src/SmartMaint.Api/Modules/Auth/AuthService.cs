using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Auth.Dtos;

namespace SmartMaint.Api.Modules.Auth;

internal sealed class AuthService(
    AppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ICurrentUser currentUser,
    IAuditService audit,
    TimeProvider clock,
    IOptions<AuthOptions> options) : IAuthService
{
    private readonly AuthOptions _options = options.Value;

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await FindByLoginAsync(request.Identifier, cancellationToken) ?? throw AuthErrors.InvalidCredentials();

        var now = clock.GetUtcNow();
        if (user.Status == UserStatus.Deactivated)
        {
            throw AuthErrors.AccountDeactivated();
        }

        if (user.IsLockedOut(now))
        {
            throw AuthErrors.AccountLocked(user.LockedUntil!.Value, now);
        }

        if (!passwordHasher.Verify(user.PasswordHash, request.Password))
        {
            user.RecordFailedLogin(now, _options.MaxFailedAttempts, TimeSpan.FromMinutes(_options.LockoutMinutes));
            await db.SaveChangesAsync(cancellationToken);
            throw user.IsLockedOut(now) ? AuthErrors.AccountLocked(user.LockedUntil!.Value, now) : AuthErrors.InvalidCredentials();
        }

        user.RecordSuccessfulLogin(now);
        // BR-16; since 01/12 (decision 20) the sign-in of every role is kept.
        audit.Record(user.Id, AuditTarget.Account, user.Id, AuditOperation.SignIn, null, new { user.Id, user.Email });

        await db.SaveChangesAsync(cancellationToken);
        return IssueToken(user);
    }

    /// <summary>
    /// The account of an e-mail address. Out-of-scope item 24 (01/12): accounts are e-mail only, so a phone number or the
    /// old username finds nobody (the same "wrong e-mail or password" answer, so it tells nothing about who exists).
    /// </summary>
    private async Task<Account?> FindByLoginAsync(string login, CancellationToken cancellationToken)
    {
        if (!login.Contains('@'))
        {
            return null;
        }

        var email = login.Trim().ToLowerInvariant();
        return await db.Accounts.SingleOrDefaultAsync(a => a.Email == email, cancellationToken);
    }

    public async Task<CurrentUserResponse> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var user = await FindCurrentUserAsync(cancellationToken);
        return CurrentUserResponse.From(user);
    }

    public async Task<LoginResponse> ChangePasswordAsync(
        ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await FindCurrentUserAsync(cancellationToken);
        if (!passwordHasher.Verify(user.PasswordHash, request.CurrentPassword))
        {
            throw AuthErrors.WrongCurrentPassword();
        }

        user.ChangePassword(passwordHasher.Hash(request.NewPassword));
        await db.SaveChangesAsync(cancellationToken);
        return IssueToken(user);
    }

    private async Task<Account> FindCurrentUserAsync(CancellationToken cancellationToken) =>
        await db.Accounts.SingleOrDefaultAsync(u => u.Id == currentUser.Id, cancellationToken)
        ?? throw AuthErrors.UserNotFound();

    private LoginResponse IssueToken(Account user)
    {
        var token = tokenService.CreateAccessToken(user);
        return new LoginResponse(token.Token, token.ExpiresAt, CurrentUserResponse.From(user));
    }
}
