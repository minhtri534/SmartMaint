using System.Security.Claims;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Core;

/// <summary>
/// Security step 5 (04/12): a token is refused on its next request when its account was deactivated, or the password
/// was reset or changed after the token was issued (Account.TokenVersion).
/// </summary>
public sealed class ActiveAccountCheckTests : IDisposable
{
    private readonly AppDbContext _db = TestDbContextFactory.Create();
    private readonly Customer _customer = new("customer", "Customer", "hash", false);

    public ActiveAccountCheckTests()
    {
        _db.Add(_customer);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    /// <summary>The claims of a token issued now for the customer (or with the given values).</summary>
    private ClaimsPrincipal Token(string? userId = "", string? version = "")
    {
        var claims = new List<Claim>();
        userId = userId == string.Empty ? _customer.Id.ToString() : userId;
        version = version == string.Empty ? _customer.TokenVersion.ToString() : version;
        if (userId is not null) claims.Add(new Claim(AppClaims.UserId, userId));
        if (version is not null) claims.Add(new Claim(AppClaims.TokenVersion, version));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
    }

    private Task<TokenRefusal> CheckAsync(ClaimsPrincipal token) => ActiveAccountCheck.CheckAsync(_db, token, default);

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Check_ActiveAccountCurrentToken_Accepted() =>
        Assert.Equal(TokenRefusal.None, await CheckAsync(Token()));

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Check_OwnPasswordChange_OldTokenRefusedNewTokenAccepted()
    {
        var old = Token();
        _customer.ChangePassword("new-hash");
        await _db.SaveChangesAsync();

        Assert.Equal(TokenRefusal.PasswordChanged, await CheckAsync(old));
        Assert.Equal(TokenRefusal.None, await CheckAsync(Token()));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Check_DeactivatedAfterSignIn_Refused()
    {
        var token = Token();
        _customer.Status = UserStatus.Deactivated;
        await _db.SaveChangesAsync();

        Assert.Equal(TokenRefusal.AccountDeactivated, await CheckAsync(token));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Check_AdministratorResetThePassword_OldTokenRefused()
    {
        var token = Token();
        _customer.ResetPassword("temporary-hash");
        await _db.SaveChangesAsync();

        Assert.Equal(TokenRefusal.PasswordReset, await CheckAsync(token));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Check_TokenFromBeforeTheUpdate_WithoutVersion_CountsAsZero()
    {
        Assert.Equal(TokenRefusal.None, await CheckAsync(Token(version: null)));
        _customer.ChangePassword("new-hash");
        await _db.SaveChangesAsync();
        Assert.Equal(TokenRefusal.PasswordChanged, await CheckAsync(Token(version: null)));
    }

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData(null)] // no "sub" claim
    [InlineData("abc")] // not a number
    [InlineData("999999")] // an account that does not exist (any more)
    public async Task Check_NoUsableAccountInTheToken_Refused(string? userId) =>
        Assert.Equal(TokenRefusal.AccountDeactivated, await CheckAsync(Token(userId: userId)));
}
