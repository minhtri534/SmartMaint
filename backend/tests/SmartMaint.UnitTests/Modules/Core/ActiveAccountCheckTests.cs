using System.Security.Claims;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Core;

/// <summary>Security step 5 (04/12): a token of an account deactivated after sign-in is refused on the next request.</summary>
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

    private static ClaimsPrincipal TokenOf(string? userId) =>
        new(new ClaimsIdentity(userId is null ? [] : [new Claim(AppClaims.UserId, userId)], "Bearer"));

    private Task<bool> CheckAsync(string? userId) => ActiveAccountCheck.IsActiveAsync(_db, TokenOf(userId), default);

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task IsActive_ActiveAccount_Accepted() =>
        Assert.True(await CheckAsync(_customer.Id.ToString()));

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task IsActive_DeactivatedAfterSignIn_Refused()
    {
        _customer.Status = UserStatus.Deactivated;
        await _db.SaveChangesAsync();

        Assert.False(await CheckAsync(_customer.Id.ToString()));
    }

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData(null)] // no "sub" claim
    [InlineData("abc")] // not a number
    [InlineData("999999")] // an account that does not exist (any more)
    public async Task IsActive_NoUsableAccountInTheToken_Refused(string? userId) =>
        Assert.False(await CheckAsync(userId));
}
