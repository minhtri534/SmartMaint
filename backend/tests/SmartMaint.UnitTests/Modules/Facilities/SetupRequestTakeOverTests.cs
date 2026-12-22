using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Modules.AssetChanges.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>Audit 22/12: a setup request whose writer lost the building goes on with another staff member of it.</summary>
public sealed class SetupRequestTakeOverTests : SetupRequestTestBase
{
    private ChangeItemRequest NewRoomInB() => Line(AssetChangeKind.AddRoom, "n1") with { FloorId = Floor3.Id, Name = "302" };

    private async Task LoseOfficeBAsync()
    {
        Db.StaffBuildingAssignments.Remove(Db.StaffBuildingAssignments.Single(a => a.StaffId == Staff.Id && a.BuildingId == OfficeB.Id));
        await Db.SaveChangesAsync();
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Withdraw_WriterLostTheBuilding_AnotherStaffTakesItOverAndSendsItAgain()
    {
        var id = await SentAsync(NewRoomInB());
        await LoseOfficeBAsync();

        As(StaffB);
        Assert.Equal([ChangeListAction.Withdraw], (await Sut.GetAsync(id, default)).AllowedActions);
        var back = await Sut.WithdrawAsync(id, default);
        Assert.Equal(StaffB.Id, back.Staff.Id);
        Assert.Null(Assert.Single(back.Items).Problem);
        await Sut.SubmitAsync(id, default);

        As(Manager);
        Assert.Equal(AssetChangeListStatus.Approved, (await Sut.ApproveAsync(id, default)).Status);
        Assert.Contains(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("taken over"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Delete_DraftOfADeactivatedWriter_IsPossibleForTheBuildingsStaff()
    {
        var draft = await DraftAsync(NewRoomInB());
        Staff.Status = UserStatus.Deactivated;
        await Db.SaveChangesAsync();

        As(StaffB);
        Assert.Contains((await Sut.ListAsync(default)), l => l.Id == draft.Id);
        await Sut.DeleteAsync(draft.Id, default);

        Assert.Empty(Db.AssetChangeLists);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Get_WriterStillLooksAfterTheBuilding_OtherStaffDoNotSeeIt()
    {
        var draft = await DraftAsync(NewRoomInB());

        As(StaffB);

        Assert.Equal("asset_change.not_found", await ErrorCodeAsync(() => Sut.GetAsync(draft.Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Get_WriterLostABuildingTheRequestDoesNotTouch_OtherStaffDoNotSeeIt()
    {
        var draft = await DraftAsync(Line(AssetChangeKind.AddRoom, "n1") with { FloorId = Floor5.Id, Name = "503" });
        await LoseOfficeBAsync();

        As(StaffB);

        Assert.Equal("asset_change.not_found", await ErrorCodeAsync(() => Sut.GetAsync(draft.Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Reject_WriterLostTheBuilding_TellsTheStaffWhoCanTakeItOver()
    {
        var id = await SentAsync(NewRoomInB());
        await LoseOfficeBAsync();
        As(Manager);

        await Sut.RejectAsync(id, new RejectChangeListRequest("The room number is taken on the plans."), default);

        Assert.Contains(Db.Notifications, n => n.UserId == StaffB.Id && n.Details.Contains("rejected"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Reject_LongestReason_FitsTheNotification()
    {
        var id = await SentAsync(NewRoomInB());

        await Sut.RejectAsync(id, new RejectChangeListRequest(new string('x', 500)), default);

        Assert.All(Db.Notifications, n => Assert.True(n.Details.Length <= 500));
    }
}
