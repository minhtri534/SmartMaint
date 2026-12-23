using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.AssetChanges;
using SmartMaint.Api.Modules.AssetChanges.Dtos;
using SmartMaint.Api.Modules.AssetChanges.Validators;
using SmartMaint.Api.Modules.Assets;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Notifications;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>Meeting note 18/11 (decision 7), tree version 24/11: staff change lists of the building tree, approved by a manager.</summary>
public sealed class AssetChangeTests : F1TestBase
{
    private readonly Manager _manager;

    public AssetChangeTests()
    {
        _manager = new Manager("manager", "Manager A", "hash", false);
        Db.Accounts.Add(_manager);
        Db.SaveChanges();
        Db.ManagerBuildingAssignments.Add(new ManagerBuildingAssignment { ManagerId = _manager.Id, BuildingId = TowerA.Id });
        Db.SaveChanges();
    }

    private AssetChangeService Sut => new(
        Db, Me, Scope, new AssetService(Db, Me, Scope, Audit, new FakeFileStorage(), Clock), new FacilityService(Db, Scope, Audit, Clock, Me, new FakeFileStorage()),
        new NotificationService(Db, Me, Clock), Audit, new FakeFileStorage(), PlanAutoAdd, Clock);

    private static ChangeItemRequest Line(AssetChangeKind kind, string key) =>
        new(kind, key, null, null, null, null, null, null, null, null, null, null, null);

    private static ChangeListRequest List(params ChangeItemRequest[] items) => new("Changes", null, items);

    /// <summary>A new room 503 on floor 5 and a new AC in it, plus the 501 AC's warranty moved.</summary>
    private ChangeListRequest FitOut() => List(
        Line(AssetChangeKind.AddRoom, "n1") with { FloorId = Floor5.Id, Name = "503" },
        Line(AssetChangeKind.AddAsset, "n2") with { ParentKey = "n1", Name = "AC 503", TypeId = SplitAc.Id, HasCopyright = false },
        Line(AssetChangeKind.EditAsset, "n3") with
        {
            AssetId = Ac501.Id, RoomId = Room501.Id, Name = "AC 501", TypeId = SplitAc.Id, ManufacturerId = Daikin.Id,
            WarrantyEndDate = new DateOnly(2028, 6, 30),
        });

    private async Task<long> SentAsync(ChangeListRequest request)
    {
        As(Staff);
        var list = await Sut.CreateAsync(request, default);
        await Sut.SubmitAsync(list.Id, default);
        As(_manager);
        return list.Id;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_FitOut_AppliesEveryLineAndTellsTheStaff()
    {
        var id = await SentAsync(FitOut());
        Assert.Contains(Db.Notifications, n => n.UserId == _manager.Id && n.Details.Contains("waits for your approval"));

        var approved = await Sut.ApproveAsync(id, default);

        Assert.Equal(AssetChangeListStatus.Approved, approved.Status);
        var room = Db.Rooms.Single(r => r.RoomNumber == "503");
        Assert.Equal(Floor5.Id, room.FloorId);
        Assert.Equal(room.Id, Db.Assets.Single(a => a.Name == "AC 503").RoomId);
        Assert.Equal(new DateOnly(2028, 6, 30), Db.Assets.Single(a => a.Id == Ac501.Id).WarrantyEndDate);
        Assert.Equal(room.Id, approved.Items.Single(i => i.Key == "n1").RoomId); // the new ids are kept on the lines
        Assert.Equal(["Tower A"], approved.BuildingNames);
        Assert.Contains(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("approved"));
        Assert.Empty(approved.AllowedActions);
        // 01/12: every role is audited: the manager's approval and each change it made, with the manager as the actor.
        Assert.Contains(Db.AuditLogs, a => a.TargetType == AuditTarget.AssetChangeList && a.Operation == AuditOperation.Action && a.AccountId == _manager.Id);
        Assert.DoesNotContain(Db.AuditLogs, a => a.AccountId == Admin.Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_NewBuildingWithAFloorARoomAndAnAsset_BuildsItWithTheManagerButNoStaff()
    {
        var id = await SentAsync(List(
            Line(AssetChangeKind.AddBuilding, "n1") with { Name = "Tower C", Address = "1 Le Loi" },
            Line(AssetChangeKind.AddFloor, "n2") with { ParentKey = "n1", Name = "1" },
            Line(AssetChangeKind.AddRoom, "n3") with { ParentKey = "n2", Name = "101" },
            Line(AssetChangeKind.AddAsset, "n4") with { ParentKey = "n3", Name = "AC 101", TypeId = SplitAc.Id }));

        await Sut.ApproveAsync(id, default);

        var tower = Db.Buildings.Single(b => b.Name == "Tower C");
        Assert.Equal("101", Db.Assets.Single(a => a.Name == "AC 101").Room.RoomNumber);
        Assert.DoesNotContain(Db.StaffBuildingAssignments, a => a.BuildingId == tower.Id);
        Assert.Contains(Db.ManagerBuildingAssignments, a => a.BuildingId == tower.Id && a.ManagerId == _manager.Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Submit_RetireAnAssetWithAnOpenCase_NamesTheLine()
    {
        Db.Cases.Add(new Case { Title = "AC broken", AssetId = Ac501.Id, RoomId = Room501.Id, Status = CaseStatus.InProgress, SubmittedAt = Clock.Now });
        await Db.SaveChangesAsync();
        As(Staff);
        var list = await Sut.CreateAsync(List(Line(AssetChangeKind.RetireAsset, "n1") with { AssetId = Ac501.Id }), default);

        Assert.Contains("open case", Assert.Single(list.Items).Problem);
        Assert.Equal("asset_change.has_problems", await ErrorCodeAsync(() => Sut.SubmitAsync(list.Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Check_AFloorInABuildingTheStaffDoesNotLookAfter_IsAProblem()
    {
        As(Staff);

        var list = await Sut.CreateAsync(List(Line(AssetChangeKind.AddFloor, "n1") with { BuildingId = OfficeB.Id, Name = "4" }), default);

        Assert.Contains("not one of yours", Assert.Single(list.Items).Problem);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Submit_EmptyDraft_Throws()
    {
        As(Staff);
        var list = await Sut.CreateAsync(List(), default);

        Assert.Equal("asset_change.empty", await ErrorCodeAsync(() => Sut.SubmitAsync(list.Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Check_RoomDeletedOnlyAfterItsAssetMovesOut_IsFine()
    {
        As(Staff);
        // The AC leaves 501 for the corridor in the same list: 501 is then empty and can go.
        var list = await Sut.CreateAsync(List(
            Line(AssetChangeKind.DeleteRoom, "n1") with { RoomId = Room501.Id },
            Line(AssetChangeKind.EditAsset, "n2") with { AssetId = Ac501.Id, RoomId = Corridor.Id, Name = "AC 501", TypeId = SplitAc.Id }), default);
        var keepsTheAc = await Sut.UpdateAsync(list.Id, List(Line(AssetChangeKind.DeleteRoom, "n1") with { RoomId = Room501.Id }), default);

        Assert.All(list.Items, i => Assert.Null(i.Problem));
        Assert.Contains("still has assets", Assert.Single(keepsTheAc.Items).Problem);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_DeleteARoom_OnlyMarksIt()
    {
        var id = await SentAsync(List(Line(AssetChangeKind.DeleteRoom, "n1") with { RoomId = Corridor.Id }));

        await Sut.ApproveAsync(id, default);

        Assert.NotNull(Db.Rooms.Single(r => r.Id == Corridor.Id).DeletedAt);
        As(Staff);
        var tree = await new FacilityService(Db, Scope, Audit, Clock, Me, new FakeFileStorage()).GetTreeAsync(default);
        Assert.DoesNotContain(tree.SelectMany(b => b.Floors).SelectMany(f => f.Rooms), r => r.Id == Corridor.Id);
        // its name is free again (02/12)
        var again = await SentAsync(List(Line(AssetChangeKind.AddRoom, "n1") with { FloorId = Floor5.Id, Name = "Corridor 5" }));
        await Sut.ApproveAsync(again, default);
        Assert.Single(Db.Rooms.Where(r => r.RoomNumber == "Corridor 5" && r.DeletedAt == null));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Reject_Manager_StaffCanEditAndSendAgain()
    {
        var id = await SentAsync(FitOut());

        var rejected = await Sut.RejectAsync(id, new RejectChangeListRequest("Room 503 is called 5-03 on the plans."), default);

        Assert.Equal(AssetChangeListStatus.Rejected, rejected.Status);
        Assert.Empty(Db.Rooms.Where(r => r.RoomNumber == "503"));
        As(Staff);
        Assert.Contains(ChangeListAction.Submit, (await Sut.GetAsync(id, default)).AllowedActions);
        As(StaffB); // another staff member: does not see it
        Assert.Equal("asset_change.not_found", await ErrorCodeAsync(() => Sut.GetAsync(id, default)));
    }

    // ----- withdraw (BM02 SR-22) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Withdraw_Writer_BackToDraftAndManagersTold()
    {
        var id = await SentAsync(FitOut());
        As(Staff);

        var back = await Sut.WithdrawAsync(id, default);

        Assert.Equal(AssetChangeListStatus.Draft, back.Status);
        Assert.Null(back.SubmittedAt);
        Assert.Contains(ChangeListAction.Edit, back.AllowedActions);
        Assert.Contains(Db.Notifications, n => n.UserId == _manager.Id && n.Details.Contains("taken back"));
        As(_manager); // a draft is the writer's own again: managers no longer see it
        Assert.Equal("asset_change.not_found", await ErrorCodeAsync(() => Sut.ApproveAsync(id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Withdraw_ManagerOrAnotherStaff_NotAllowed()
    {
        var id = await SentAsync(FitOut());

        Assert.Equal("asset_change.action_not_allowed", await ErrorCodeAsync(() => Sut.WithdrawAsync(id, default)));
        As(StaffB);
        Assert.Equal("asset_change.not_found", await ErrorCodeAsync(() => Sut.WithdrawAsync(id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Withdraw_DraftOrApprovedList_NotAllowed()
    {
        As(Staff);
        var draft = await Sut.CreateAsync(FitOut(), default);
        Assert.Equal("asset_change.action_not_allowed", await ErrorCodeAsync(() => Sut.WithdrawAsync(draft.Id, default)));

        var id = await SentAsync(FitOut() with { Title = "Second" });
        await Sut.ApproveAsync(id, default);
        As(Staff);
        Assert.Equal("asset_change.action_not_allowed", await ErrorCodeAsync(() => Sut.WithdrawAsync(id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Check_TwoNewRoomsWithTheSameNumber_TheSecondHasAProblem()
    {
        As(Staff);

        var list = await Sut.CreateAsync(List(
            Line(AssetChangeKind.AddRoom, "n1") with { FloorId = Floor5.Id, Name = "503" },
            Line(AssetChangeKind.AddRoom, "n2") with { FloorId = Floor5.Id, Name = " 503 " }), default);

        Assert.Null(list.Items[0].Problem);
        Assert.Contains("already has a room", list.Items[1].Problem);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Validator_AddAssetWithoutRoomOrTypeOrWithABadKey_IsInvalid()
    {
        var result = new ChangeListRequestValidator().Validate(List(Line(AssetChangeKind.AddAsset, "b1") with { Name = "AC" }));

        Assert.Contains(result.Errors, e => e.ErrorMessage == "Choose the room of the asset.");
        Assert.Contains(result.Errors, e => e.ErrorMessage == "Choose the asset type.");
        Assert.Contains(result.Errors, e => e.ErrorMessage == "A line key looks like n1.");
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Submit_NewTypeForAnAssetInAPlan_NamesTheLine()
    {
        var fan = new AssetType { CategoryId = Hvac.Id, Code = "FAN", Name = "Fan" };
        Db.AssetTypes.Add(fan);
        Db.MaintenanceTriggers.Add(new MaintenanceTrigger
        {
            Name = "Split AC service", StaffId = Staff.Id, Status = TriggerStatus.Active,
            Details = [new MaintenanceWorkOrderDetail { AssetTypeId = SplitAc.Id, Assets = [new MaintenanceWorkOrderAsset { AssetId = Ac501.Id }] }],
        });
        await Db.SaveChangesAsync();
        As(Staff);

        var list = await Sut.CreateAsync(List(
            Line(AssetChangeKind.EditAsset, "n1") with { AssetId = Ac501.Id, RoomId = Room501.Id, Name = "AC 501", TypeId = fan.Id }), default);

        Assert.Contains("maintenance plan", Assert.Single(list.Items).Problem);
        Assert.Equal("asset_change.has_problems", await ErrorCodeAsync(() => Sut.SubmitAsync(list.Id, default)));
    }
}
