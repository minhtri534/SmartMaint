using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.CatalogAdmin;
using SmartMaint.Api.Modules.CatalogAdmin.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>Audit 22/12: the category of the maintenance job's work orders belongs to the system, not to the Administrator.</summary>
public sealed class SystemCategoryTests : F1TestBase
{
    private CatalogAdminService Sut => new(Db, Audit, Clock);

    private async Task<CaseCategory> PreventiveAsync()
    {
        var category = new CaseCategory { GroupName = "General", Name = "Preventive maintenance", ArchivedAt = Clock.Now };
        Db.CaseCategories.Add(category);
        await Db.SaveChangesAsync();
        return category;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task SystemCategory_RestoreRenameOrDelete_IsRefused()
    {
        var c = await PreventiveAsync();

        Assert.Equal("catalog.system_item", await ErrorCodeAsync(() => Sut.SetCaseCategoryArchivedAsync(c.Id, false, default)));
        Assert.Equal("catalog.system_item", await ErrorCodeAsync(() => Sut.SaveCaseCategoryAsync(c.Id, new CaseCategoryRequest("Service", null, null), default)));
        Assert.Equal("catalog.system_item", await ErrorCodeAsync(() => Sut.DeleteCaseCategoryAsync(c.Id, default)));
        Assert.NotNull(Db.CaseCategories.Single().ArchivedAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task ListCaseCategories_LeavesTheSystemCategoryOut()
    {
        await PreventiveAsync();
        await Sut.SaveCaseCategoryAsync(null, new CaseCategoryRequest("Leak", null, null), default);

        Assert.Equal("Leak", Assert.Single(await Sut.ListCaseCategoriesAsync(default)).Name);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SaveCaseCategory_TheSystemName_IsRefusedInGeneralOnly()
    {
        Assert.Equal("catalog.system_item", await ErrorCodeAsync(() =>
            Sut.SaveCaseCategoryAsync(null, new CaseCategoryRequest(" preventive maintenance ", null, null), default)));

        var ofAType = await Sut.SaveCaseCategoryAsync(null, new CaseCategoryRequest("Preventive maintenance", null, SplitAc.Id), default);
        Assert.Equal(SplitAc.Name, ofAType.GroupName);
    }
}
