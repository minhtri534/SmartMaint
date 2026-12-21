using SmartMaint.Api.Modules.Assets.Dtos;
using SmartMaint.Api.Modules.Assets.Validators;
using SmartMaint.Api.Modules.CatalogAdmin.Dtos;
using SmartMaint.Api.Modules.CatalogAdmin.Validators;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>Council 21/12: a believable warranty end date and a real phone number for a manufacturer.</summary>
public sealed class DataRuleValidatorTests
{
    private static AssetRequest Asset(DateOnly? warranty) => new("Split AC 2.5HP", 1, 1, null, false, warranty);

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void Asset_WarrantyInTwoYearsOrNone_IsValid()
    {
        Assert.True(new AssetRequestValidator().Validate(Asset(new DateOnly(2028, 12, 21))).IsValid);
        Assert.True(new AssetRequestValidator().Validate(Asset(null)).IsValid);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Asset_WarrantyInYear1900Or2200_IsInvalid()
    {
        Assert.False(new AssetRequestValidator().Validate(Asset(new DateOnly(1900, 1, 1))).IsValid);
        Assert.False(new AssetRequestValidator().Validate(Asset(new DateOnly(2200, 1, 1))).IsValid);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Asset_WarrantyOnTheEdgesOfTheRange()
    {
        Assert.True(new AssetRequestValidator().Validate(Asset(new DateOnly(1990, 1, 1))).IsValid);
        Assert.True(new AssetRequestValidator().Validate(Asset(new DateOnly(2099, 12, 31))).IsValid);
        Assert.False(new AssetRequestValidator().Validate(Asset(new DateOnly(1989, 12, 31))).IsValid);
        Assert.False(new AssetRequestValidator().Validate(Asset(new DateOnly(2100, 1, 1))).IsValid);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void Manufacturer_PhoneWithCountryCodeOrEmpty_IsValid()
    {
        Assert.True(new ManufacturerRequestValidator().Validate(new ManufacturerRequest("Daikin", "+84 28 3822 1234", null)).IsValid);
        Assert.True(new ManufacturerRequestValidator().Validate(new ManufacturerRequest("Daikin", null, null)).IsValid);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Manufacturer_PhoneWithLetters_IsInvalid() =>
        Assert.False(new ManufacturerRequestValidator().Validate(new ManufacturerRequest("Daikin", "call-us-now", null)).IsValid);

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Manufacturer_PhoneOfSevenOrEightDigits()
    {
        Assert.False(new ManufacturerRequestValidator().Validate(new ManufacturerRequest("Daikin", "1234567", null)).IsValid);
        Assert.True(new ManufacturerRequestValidator().Validate(new ManufacturerRequest("Daikin", "12345678", null)).IsValid);
    }
}
