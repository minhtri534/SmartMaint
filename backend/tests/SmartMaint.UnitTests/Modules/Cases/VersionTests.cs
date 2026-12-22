using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Errors;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>Audit 22/12: the version of a record (IVersioned), shown on a case.</summary>
public sealed class VersionTests : CaseTestBase
{
    private async Task<Case> CaseAsync()
    {
        var id = (await NewCaseAsync()).Id;
        return Db.Cases.Single(c => c.Id == id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Save_ChangedRecord_RaisesItsVersion()
    {
        var c = await CaseAsync();
        var before = c.Version;

        c.Title = "Another title";
        await Db.SaveChangesAsync();

        Assert.Equal(before + 1, c.Version);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Touch_OnlyAChildRowChanged_RaisesTheVersionOnce()
    {
        var c = await CaseAsync();
        var before = c.Version;

        c.Costs.Add(new Cost { Kind = CostKind.Other, Name = "Part", Amount = 1000 });
        Db.Touch(c);
        await Db.SaveChangesAsync();

        Assert.Equal(before + 1, c.Version);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Save_RecordSavedBySomeoneElseMeanwhile_IsRefused()
    {
        var c = await CaseAsync();
        Db.Entry(c).Property(x => x.Version).OriginalValue = c.Version - 1; // read before the other save

        c.Title = "Another title";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Db.SaveChangesAsync());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task EnsureVersion_OldForm_IsRefusedAndAnUnknownVersionPasses()
    {
        var c = await CaseAsync();

        c.EnsureVersion(c.Version);
        c.EnsureVersion(null);

        Assert.Equal("data.changed", Assert.Throws<AppException>(() => c.EnsureVersion(c.Version - 1)).Code);
    }
}
