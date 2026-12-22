using SmartMaint.Api.Common.Storage;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Maintenance;
using SmartMaint.Api.Modules.Notifications;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>
/// Audit 22/12: an approval never overwrites a newer change, a failed save keeps the lines, an asset with an open case
/// stays as it is, and a move to another building leaves the old building's plans.
/// </summary>
public sealed class SetupRequestSafetyTests : SetupRequestTestBase
{
    // ----- a line written before someone else's change -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_LineOlderThanAnotherApprovedChange_IsRefusedAndKeepsTheNewerValues()
    {
        var old = await SentAsync(EditAc() with { WarrantyEndDate = new DateOnly(2028, 6, 30) });
        Clock.Now = Clock.Now.AddHours(1);
        var move = await SentAsync(EditAc() with { RoomId = Corridor.Id });
        await Sut.ApproveAsync(move, default);

        Assert.Contains("since this line was written", Assert.Single((await Sut.GetAsync(old, default)).Items).Problem);
        Assert.Equal("asset_change.has_problems", await ErrorCodeAsync(() => Sut.ApproveAsync(old, default)));
        Assert.Equal(Corridor.Id, Db.Assets.Single(a => a.Id == Ac501.Id).RoomId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Check_BuildingChangedSinceTheLine_IsAProblem()
    {
        var draft = await DraftAsync(Line(AssetChangeKind.EditBuilding, "n1") with { BuildingId = TowerA.Id, Name = "Tower A", Address = "Old" });
        Clock.Now = Clock.Now.AddHours(1);
        TowerA.YearInUse = 2015;
        await Db.SaveChangesAsync();

        Assert.Contains("since this line was written", Assert.Single((await Sut.GetAsync(draft.Id, default)).Items).Problem);
    }

    // ----- an interrupted save -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Update_PhotoCannotBeStored_KeepsTheSavedLines()
    {
        var draft = await DraftAsync(
            Line(AssetChangeKind.AddRoom, "n1") with { FloorId = Floor5.Id, Name = "503" },
            Line(AssetChangeKind.AddRoom, "n2") with { FloorId = Floor5.Id, Name = "504" });

        await Assert.ThrowsAsync<IOException>(() => With(new BrokenStorage()).UpdateAsync(draft.Id,
            List(Line(AssetChangeKind.AddAsset, "n1") with
            {
                RoomId = Room501.Id, Name = "New AC", TypeId = SplitAc.Id, Photo = "data:image/jpeg;base64,/9j/4AAQ",
            }), default));

        Assert.Equal(["503", "504"], (await Sut.GetAsync(draft.Id, default)).Items.Select(i => i.Name));
    }

    // ----- an asset with an open case -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Check_MoveRetypeOrShrinkWithAnOpenCase_IsAProblem()
    {
        await OpenCaseAsync();
        var fan = new AssetType { CategoryId = Hvac.Id, Code = "FAN", Name = "Fan" };
        Db.AssetTypes.Add(fan);
        await Db.SaveChangesAsync();

        foreach (var line in new[] { EditAc() with { RoomId = Corridor.Id }, EditAc() with { TypeId = fan.Id } })
        {
            Assert.Contains("open case", Assert.Single((await DraftAsync(line)).Items).Problem);
        }
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Check_LotWithAnOpenCase_MayGrowButNotShrink()
    {
        SplitAc.Tracking = AssetTracking.Bulk;
        Ac501.Quantity = 10;
        await Db.SaveChangesAsync();
        await OpenCaseAsync(affected: 8);

        Assert.Contains("open case", Assert.Single((await DraftAsync(EditAc() with { Quantity = 9 })).Items).Problem);
        Assert.Null(Assert.Single((await DraftAsync(EditAc() with { Quantity = 10 })).Items).Problem);
        Assert.Null(Assert.Single((await DraftAsync(EditAc() with { Quantity = 11 })).Items).Problem);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Check_RenameWithAnOpenCaseOrMoveAfterItClosed_IsFine()
    {
        var c = await OpenCaseAsync();
        Assert.Null(Assert.Single((await DraftAsync(EditAc() with { Name = "AC 501 new" })).Items).Problem);

        c.Status = CaseStatus.Closed;
        await Db.SaveChangesAsync();
        Assert.Null(Assert.Single((await DraftAsync(EditAc() with { RoomId = Corridor.Id })).Items).Problem);
    }

    // ----- a move to another building -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_MoveToAnotherBuilding_LeavesThePlanAndTellsItsStaff()
    {
        var plan = await PlanAsync("AC service", Ac501, await SecondAcAsync());
        var version = plan.Version;
        var id = await SentAsync(EditAc() with { RoomId = Room301.Id });

        await Sut.ApproveAsync(id, default);

        Assert.DoesNotContain(Db.MaintenanceWorkOrderAssets, a => a.AssetId == Ac501.Id);
        Assert.Single(Db.MaintenanceWorkOrderAssets);
        Assert.Contains(Db.Notifications, n => n.UserId == StaffB.Id && n.Details.Contains("AC service"));
        Assert.True(plan.Version > version);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Check_MoveTheOnlyAssetOfAPlanToAnotherBuilding_IsAProblem()
    {
        await PlanAsync("AC service", Ac501);

        var draft = await DraftAsync(EditAc() with { RoomId = Room301.Id });

        Assert.Contains("only asset of the maintenance plan \"AC service\"", Assert.Single(draft.Items).Problem);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_MoveInsideTheBuilding_KeepsThePlan()
    {
        await PlanAsync("AC service", Ac501);
        var id = await SentAsync(EditAc() with { RoomId = Corridor.Id });

        await Sut.ApproveAsync(id, default);

        Assert.Single(Db.MaintenanceWorkOrderAssets, a => a.AssetId == Ac501.Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Check_MoveEveryAssetOfAPlanInOneRequest_TheLastOneIsAProblem()
    {
        var second = await SecondAcAsync();
        await PlanAsync("AC service", Ac501, second);

        var draft = await DraftAsync(
            EditAc() with { RoomId = Room301.Id },
            EditAc("n2") with { AssetId = second.Id, Name = second.Name, RoomId = Room301.Id });

        Assert.Null(draft.Items[0].Problem);
        Assert.Contains("only asset", draft.Items[1].Problem);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task PlanPage_ATriggerLostItsOnlyAsset_StillOpens()
    {
        var plan = await PlanAsync("AC service", Ac501);
        var other = new MaintenanceWorkOrderDetail
        {
            AssetTypeId = SplitAc.Id, Assets = [new MaintenanceWorkOrderAsset { AssetId = (await SecondAcAsync()).Id, StartTime = new DateOnly(2026, 12, 10) }],
        };
        plan.Details.Add(other);
        plan.StartDate = new DateOnly(2026, 12, 1);
        var (checklist, priority) = (new CaseChecklist { Name = "AC check" }, new PriorityLevel { Code = CasePriority.Normal, Name = "Normal" });
        plan.Details.ForEach(d => (d.Checklist, d.PriorityLevel) = (checklist, priority));
        await Db.SaveChangesAsync();
        var id = await SentAsync(EditAc() with { RoomId = Room301.Id });
        await Sut.ApproveAsync(id, default);

        var notifications = new NotificationService(Db, Me, Clock);
        var detail = await new MaintenancePlanService(
            Db, Me, Scope, notifications, Audit, new MaintenanceGenerator(Db, notifications, Clock), Clock).GetAsync(plan.Id, default);

        Assert.Equal(TowerA.Id, detail.BuildingId);
        Assert.Equal([0, 1], detail.Triggers.Select(t => t.Assets.Count));
    }

    // ----- the asset page after the move -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task AssetHistory_CasesOfTheOldBuilding_HaveNoTitleForTheNewStaff()
    {
        await OpenCaseAsync("Tenant 501 private", CaseStatus.Closed);
        Ac501.RoomId = Room301.Id;
        await Db.SaveChangesAsync();
        await OpenCaseAsync("Broken again");

        As(StaffB); // Office B only
        var asset = await Assets.GetAsync(Ac501.Id, default);
        Assert.Equal(2, asset.CaseCount);
        Assert.Equal(["Broken again", null], asset.History!.OrderByDescending(c => c.Id).Select(c => c.Title));

        As(Staff); // both buildings
        Assert.All((await Assets.GetAsync(Ac501.Id, default)).History!, c => Assert.NotNull(c.Title));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdateAsset_MovedWithAnOpenCase_Throws()
    {
        await OpenCaseAsync();
        As(Manager);

        Assert.Equal("asset.open_case_change", await ErrorCodeAsync(() => Assets.UpdateAsync(Ac501.Id,
            new SmartMaint.Api.Modules.Assets.Dtos.AssetRequest(Ac501.Name, Corridor.Id, SplitAc.Id, null, false, null), default)));
    }

    /// <summary>A storage that is down.</summary>
    private sealed class BrokenStorage : IFileStorage
    {
        public Task<string> SaveAsync(string folder, UploadedFile file, CancellationToken cancellationToken) =>
            throw new IOException("Storage is down.");

        public Task<IReadOnlyDictionary<string, string>> GetUrlsAsync(IReadOnlyCollection<string> paths, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
    }
}
