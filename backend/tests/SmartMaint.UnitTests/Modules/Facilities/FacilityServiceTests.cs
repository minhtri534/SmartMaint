using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Facilities.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>AST-01: the tree and its create / edit / delete.</summary>
public sealed class FacilityServiceTests : F1TestBase
{
    private FacilityService Sut => new(Db, Scope, Audit, Clock, Me, new FakeFileStorage());

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task GetTree_Staff_SeesOnlyTheirBuildingWithAssetCounts()
    {
        As(Staff);

        var tree = await Sut.GetTreeAsync(default);

        var tower = Assert.Single(tree);
        Assert.Equal("Tower A", tower.Name);
        var room = Assert.Single(tower.Floors).Rooms.Single(r => r.RoomNumber == "501");
        Assert.Equal(1, room.AssetCount);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task CreateFloorAndRoom_Admin_AddsThemAndAudits()
    {
        var floor = await Sut.CreateFloorAsync(new FloorRequest(TowerA.Id, "12"), default);
        var room = await Sut.CreateRoomAsync(new RoomRequest(floor.Id, "1201"), default);

        Assert.Equal("Floor 12", floor.Name);
        Assert.Equal("1201", room.RoomNumber);
        Assert.Equal(2, Db.AuditLogs.Count(a => a.Operation == AuditOperation.Create));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task CreateRoom_SameNumberOnTheSameFloorInOtherCase_Throws() =>
        Assert.Equal("facility.room_taken",
            await ErrorCodeAsync(() => Sut.CreateRoomAsync(new RoomRequest(Floor5.Id, "corridor 5"), default)));

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task DeleteRoom_WithAnAsset_Throws() =>
        Assert.Equal("facility.not_empty", await ErrorCodeAsync(() => Sut.DeleteRoomAsync(Room501.Id, default)));

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task DeleteFloor_WhenItsLastRoomIsGone_Succeeds()
    {
        var floor = await Sut.CreateFloorAsync(new FloorRequest(OfficeB.Id, "4"), default);
        var room = await Sut.CreateRoomAsync(new RoomRequest(floor.Id, "401"), default);
        Assert.Equal("facility.not_empty", await ErrorCodeAsync(() => Sut.DeleteFloorAsync(floor.Id, default)));

        await Sut.DeleteRoomAsync(room.Id, default);
        await Sut.DeleteFloorAsync(floor.Id, default);

        Assert.NotNull(Db.Floors.Single(f => f.Id == floor.Id).DeletedAt); // marked, not removed (meeting note 18/11)
        Assert.DoesNotContain((await Sut.GetTreeAsync(default)).SelectMany(b => b.Floors), f => f.Id == floor.Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task GetTree_FloorsAreOrderedBasementGroundThenNumbers()
    {
        foreach (var number in new[] { "10", "G", "B1", "2" })
        {
            await Sut.CreateFloorAsync(new FloorRequest(OfficeB.Id, number), default);
        }

        var office = (await Sut.GetTreeAsync(default)).Single(b => b.Name == "Office B");

        Assert.Equal(["B1", "G", "2", "3", "10"], office.Floors.Select(f => f.FloorNumber));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task CreateBuilding_NameAlreadyUsed_Throws() =>
        Assert.Equal("facility.building_name_taken",
            await ErrorCodeAsync(() => Sut.CreateBuildingAsync(new BuildingRequest("TOWER A", null), default)));

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task DeletedBuildingFloorAndRoom_TheirNamesCanBeUsedAgain()
    {
        var floor = await Sut.CreateFloorAsync(new FloorRequest(OfficeB.Id, "4"), default);
        var room = await Sut.CreateRoomAsync(new RoomRequest(floor.Id, "401"), default);
        var building = await Sut.CreateBuildingAsync(new BuildingRequest("Tower C", null), default);
        await Sut.DeleteRoomAsync(room.Id, default);

        Assert.NotEqual(room.Id, (await Sut.CreateRoomAsync(new RoomRequest(floor.Id, "401"), default)).Id);
        await Sut.DeleteRoomAsync(Db.Rooms.Single(r => r.RoomNumber == "401" && r.DeletedAt == null).Id, default);
        await Sut.DeleteFloorAsync(floor.Id, default);
        Assert.NotEqual(floor.Id, (await Sut.CreateFloorAsync(new FloorRequest(OfficeB.Id, "4"), default)).Id);
        await Sut.DeleteBuildingAsync(building.Id, default);
        Assert.NotEqual(building.Id, (await Sut.CreateBuildingAsync(new BuildingRequest("Tower C", null), default)).Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task DeleteBuilding_FreesItsPrimaryForAnotherBuilding()
    {
        var building = await Sut.CreateBuildingAsync(new BuildingRequest("Tower C", null), default);
        var staff = new Staff("staffc", "Staff C", "hash", false);
        Db.Add(new StaffBuildingAssignment { Staff = staff, BuildingId = building.Id, IsPrimary = true });
        await Db.SaveChangesAsync();

        await Sut.DeleteBuildingAsync(building.Id, default);

        Assert.False(Assert.Single(Db.StaffBuildingAssignments, a => a.StaffId == staff.Id).IsPrimary);
    }
}
