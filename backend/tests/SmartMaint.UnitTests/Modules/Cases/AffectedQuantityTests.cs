using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>Council 21/12: a request about a lot (bulk asset) says how many of it are broken.</summary>
public sealed class AffectedQuantityTests : CaseTestBase
{
    private async Task LotOfFiveAsync()
    {
        AcInRoomA.Quantity = 5;
        await Db.SaveChangesAsync();
        As(Customer);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Create_ThreeOfALotOfFive_KeepsTheNumber()
    {
        await LotOfFiveAsync();

        var c = await Sut.CreateAsync(NewRequest(NotCooling, RoomA, AcInRoomA.Id) with { AffectedQuantity = 3 }, default);

        Assert.Equal((5, 3), (c.Asset!.Quantity, c.Asset.AffectedQuantity!.Value));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Create_MoreThanTheLotHolds_IsRefused()
    {
        await LotOfFiveAsync();

        var code = await ErrorCodeAsync(() =>
            Sut.CreateAsync(NewRequest(NotCooling, RoomA, AcInRoomA.Id) with { AffectedQuantity = 6 }, default));

        Assert.Equal("case.affected_quantity", code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Create_TheWholeLot_IsAccepted()
    {
        await LotOfFiveAsync();

        var c = await Sut.CreateAsync(NewRequest(NotCooling, RoomA, AcInRoomA.Id) with { AffectedQuantity = 5 }, default);

        Assert.Equal(5, c.Asset!.AffectedQuantity);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Create_SingleItemWithOne_StoresNoNumber()
    {
        As(Customer);

        var c = await Sut.CreateAsync(NewRequest(NotCooling, RoomA, AcInRoomA.Id) with { AffectedQuantity = 1 }, default);

        Assert.Null(c.Asset!.AffectedQuantity);
    }
}
