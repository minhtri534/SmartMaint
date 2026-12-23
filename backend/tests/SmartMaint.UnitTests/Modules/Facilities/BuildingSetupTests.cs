using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.AssetChanges.Dtos;
using SmartMaint.Api.Modules.AssetChanges.Validators;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Facilities.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>
/// Team notes 23/12: a whole building in one setup request (floors, rooms, areas with m²), the floor plan image the staff
/// upload and who may see it.
/// </summary>
public sealed class BuildingSetupTests : SetupRequestTestBase
{
    private const string Image = "data:image/jpeg;base64,/9j/4AAQ";
    private readonly FakeFileStorage _storage = new();

    private FacilityService Facilities => new(Db, Scope, Audit, Clock, Me, _storage);

    private static ChangeItemRequest Room(string key, string floorKey, string name, RoomKind kind = RoomKind.Leased, decimal? area = null) =>
        Line(AssetChangeKind.AddRoom, key) with { ParentKey = floorKey, Name = name, RoomKind = kind, AreaM2 = area };

    // ----- a new building in one request -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_NewBuildingWithFloorsRoomsAreasAndElevators_CreatesAllOfThem()
    {
        var id = await SentAsync(
            Line(AssetChangeKind.AddBuilding, "n1") with { Name = "Tower C" },
            Line(AssetChangeKind.AddFloor, "n2") with { ParentKey = "n1", Name = "B1" },
            Line(AssetChangeKind.AddFloor, "n3") with { ParentKey = "n1", Name = "G" },
            Room("n4", "n3", "G01", area: 82.5m),
            Room("n5", "n3", "Elevator shaft", RoomKind.Common, 12),
            Line(AssetChangeKind.AddAsset, "n6") with { ParentKey = "n5", Name = "Elevator 1", TypeId = SplitAc.Id },
            Line(AssetChangeKind.AddAsset, "n7") with { ParentKey = "n5", Name = "Elevator 2", TypeId = SplitAc.Id });

        var list = await Sut.ApproveAsync(id, default);

        var building = (await Facilities.GetTreeAsync(default)).Single(b => b.Name == "Tower C");
        Assert.Equal(["B1", "G"], building.Floors.Select(f => f.FloorNumber)); // basements first
        Assert.Equal([("Elevator shaft", RoomKind.Common, 12m), ("G01", RoomKind.Leased, 82.5m)],
            building.Floors[1].Rooms.Select(r => (r.RoomNumber, r.Kind, r.AreaM2!.Value)));
        Assert.Equal(2, building.Floors[1].Rooms[0].AssetCount);
        Assert.All(list.Items.Where(i => i.Kind == AssetChangeKind.AddAsset), i => Assert.NotNull(i.AssetId)); // ids written back
        Assert.All(list.Items.Where(i => i.Kind == AssetChangeKind.AddRoom), i => Assert.NotNull(i.RoomId));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Submit_TwoNewFloorsWithTheSameName_IsRefused()
    {
        var draft = await DraftAsync(
            Line(AssetChangeKind.AddFloor, "n1") with { BuildingId = TowerA.Id, Name = "B1" },
            Line(AssetChangeKind.AddFloor, "n2") with { BuildingId = TowerA.Id, Name = "b1" });

        Assert.Equal("asset_change.has_problems", await ErrorCodeAsync(() => Sut.SubmitAsync(draft.Id, default)));
    }

    [Theory]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Validator_LinesOfOneRequest_AtMostAThousand(int count, bool valid)
    {
        var lines = Enumerable.Range(1, count).Select(i => Room($"n{i}", "n0", $"R{i}")).ToArray();

        Assert.Equal(valid, new ChangeListRequestValidator().Validate(List(lines)).IsValid);
    }

    [Theory]
    [InlineData(0.5, false)]
    [InlineData(1, true)]
    [InlineData(1_000_000, true)]
    [InlineData(1_000_001, false)]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Validator_RoomArea_StaysInRange(double area, bool valid) =>
        Assert.Equal(valid, new ChangeListRequestValidator().Validate(List(Room("n1", "n0", "501", area: (decimal)area))).IsValid);

    // ----- floor plan -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_FloorWithAPlanImage_StaffAndManagerCanSeeIt()
    {
        var id = await SentAsync(Line(AssetChangeKind.RenameFloor, "n1") with { FloorId = Floor5.Id, Name = "5", Photo = Image });
        await Sut.ApproveAsync(id, default);

        foreach (var reader in new Account[] { Staff, Manager })
        {
            As(reader);
            var plan = await Facilities.GetFloorPlanAsync(Floor5.Id, default);
            Assert.Equal(("Floor 5", "Tower A"), (plan.FloorName, plan.BuildingName));
            Assert.StartsWith("https://files.test/floor-plans/", plan.Url);
        }
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Create_RenamingAFloorAndSendingItsPlanBack_KeepsThePlan()
    {
        var first = await SentAsync(Line(AssetChangeKind.RenameFloor, "n1") with { FloorId = Floor5.Id, Name = "5", Photo = Image });
        await Sut.ApproveAsync(first, default);
        var path = Db.Floors.Single(f => f.Id == Floor5.Id).PlanPath!;

        var id = await SentAsync(Line(AssetChangeKind.RenameFloor, "n1") with { FloorId = Floor5.Id, Name = "5A", Photo = path });
        await Sut.ApproveAsync(id, default);

        var floor = Db.Floors.Single(f => f.Id == Floor5.Id);
        Assert.Equal(("5A", path), (floor.FloorNumber, floor.PlanPath));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Create_FloorPlanPathOfAnotherFloor_IsRefused()
    {
        const string stranger = "floor-plans/2026/12/0123456789abcdef0123456789abcdef.jpg";

        Assert.Equal("asset.unknown_photo", await ErrorCodeAsync(() =>
            DraftAsync(Line(AssetChangeKind.RenameFloor, "n1") with { FloorId = Floor5.Id, Name = "5", Photo = stranger })));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task FloorPlan_FloorWithoutOne_HasNoUrl()
    {
        As(Staff);

        Assert.Null((await Facilities.GetFloorPlanAsync(Floor5.Id, default)).Url);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task FloorPlan_StaffOfAnotherBuilding_IsNotFound()
    {
        As(StaffB);

        Assert.Equal("facility.not_found", await ErrorCodeAsync(() => Facilities.GetFloorPlanAsync(Floor5.Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task FloorPlan_Technician_OnlyTheFloorsOfTheirOwnCases()
    {
        var technician = new Technician("tech", "Tech", "hash", false);
        Db.Accounts.Add(technician);
        await Db.SaveChangesAsync();
        var c = await OpenCaseAsync();
        As(technician);
        Assert.Equal("facility.not_found", await ErrorCodeAsync(() => Facilities.GetFloorPlanAsync(Floor5.Id, default)));

        c.AssignedTechnicianId = technician.Id;
        await Db.SaveChangesAsync();

        Assert.Equal("Floor 5", (await Facilities.GetFloorPlanAsync(Floor5.Id, default)).FloorName);
        Assert.Equal("facility.not_found", await ErrorCodeAsync(() => Facilities.GetFloorPlanAsync(Floor3.Id, default)));
    }
}
