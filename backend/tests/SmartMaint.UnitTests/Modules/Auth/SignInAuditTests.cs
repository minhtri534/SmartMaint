using SmartMaint.Api.Common.Errors;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Auth;
using SmartMaint.Api.Modules.Auth.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Auth;

/// <summary>BR-16: refused sign-ins, locks and own password changes are in the audit log, without any password.</summary>
public sealed class SignInAuditTests : IDisposable
{
    private const string Password = "Correct@123";
    private const string Wrong = "Wrong@123";

    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero));
    private readonly PasswordHasher _hasher = new();
    private readonly FakeCurrentUser _me = new() { IsAuthenticated = false };
    private readonly AppDbContext _db;
    private readonly AuthService _sut;
    private readonly Staff _user;

    public SignInAuditTests()
    {
        _db = TestDbContextFactory.Create(_clock);
        _sut = new AuthService(_db, _hasher, new FakeTokenService(), _me, new AuditService(_db, _me, _clock), _clock,
            Microsoft.Extensions.Options.Options.Create(new AuthOptions { MaxFailedAttempts = 5, LockoutMinutes = 15 }));
        _user = new Staff("user.one", "Test User", _hasher.Hash(Password), false) { Email = "user.one@test.local" };
        _db.Accounts.Add(_user);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private Task<AppException> RefusedAsync(string login, string password) =>
        Assert.ThrowsAsync<AppException>(() => _sut.LoginAsync(new LoginRequest(login, password), default));

    private int Count(AuditOperation operation) => _db.AuditLogs.Count(a => a.Operation == operation);

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Login_WrongPassword_IsAuditedWithoutThePassword()
    {
        await RefusedAsync(_user.Email, Wrong);

        var row = Assert.Single(_db.AuditLogs);
        Assert.Equal(AuditOperation.SignInFailed, row.Operation);
        Assert.Equal((_user.Id, (long?)_user.Id), (row.AccountId, row.TargetId));
        Assert.Contains("wrong_password", row.NewValue);
        Assert.DoesNotContain(Wrong, row.NewValue);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Login_FifthWrongPassword_AuditsTheLockOnce_AndATryWhileLockedAsFailed()
    {
        for (var i = 0; i < 4; i++) await RefusedAsync(_user.Email, Wrong);
        Assert.Equal(0, Count(AuditOperation.AccountLocked));

        await RefusedAsync(_user.Email, Wrong);
        await RefusedAsync(_user.Email, Password);

        Assert.Equal(1, Count(AuditOperation.AccountLocked));
        Assert.Equal(6, Count(AuditOperation.SignInFailed));
        Assert.Contains("\"reason\":\"locked\"", _db.AuditLogs.OrderBy(a => a.Id).Last().NewValue);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Login_UnknownEmail_LeavesNoRow()
    {
        await RefusedAsync("nobody@test.local", Wrong);

        Assert.Empty(_db.AuditLogs);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Login_DeactivatedAccount_IsAudited()
    {
        _user.Status = UserStatus.Deactivated;
        await _db.SaveChangesAsync();

        await RefusedAsync(_user.Email, Password);

        Assert.Contains("\"reason\":\"deactivated\"", Assert.Single(_db.AuditLogs).NewValue);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task ChangePassword_IsAuditedWithoutAnyPassword()
    {
        _me.Id = _user.Id;
        _me.IsAuthenticated = true;

        await _sut.ChangePasswordAsync(new ChangePasswordRequest(Password, "NewPass@456"), default);

        var row = Assert.Single(_db.AuditLogs);
        Assert.Equal(AuditOperation.ChangePassword, row.Operation);
        Assert.DoesNotContain("NewPass", row.NewValue);
        Assert.DoesNotContain(_user.PasswordHash, row.NewValue);
    }
}
