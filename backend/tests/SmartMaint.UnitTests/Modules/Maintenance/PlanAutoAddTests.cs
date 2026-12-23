using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.AssetChanges;
using SmartMaint.Api.Modules.AssetChanges.Dtos;
using SmartMaint.Api.Modules.Assets;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Maintenance;
using SmartMaint.Api.Modules.Maintenance.Dtos;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Maintenance;

/// <summary>
/// Council 21/12, comment 6: a new asset approved on a setup request joins the running plans of its building that already
/// service its type ("auto-add new assets" on), with its first due day on the plan's rhythm and the plan's usual technician.
/// The clock is 2026-10-28 08:00 UTC (15:00 in Vietnam).
/// </summary>
public sealed class PlanAutoAddTests : CaseTestBase
{
    private readonly CaseChecklist _checklist;

    public PlanAutoAddTests()
    {
        _checklist = new CaseChecklist { Name = "Split AC monthly service", Tasks = [new ChecklistTask { Name = "Clean the filters" }] };
        Db.CaseChecklists.Add(_checklist);
        Db.SaveChanges();
    }

    private static readonly DateOnly Today = new(2026, 10, 28);

    private AuditService Audit => new(Db, Me, Clock);
    private BuildingScope Scope => new(Db, Me);
    private MaintenanceGenerator Generator => new(Db, Notifications, Clock);
    private MaintenancePlanService Plans => new(Db, Me, Scope, Notifications, Audit, Generator, Clock);
    private AssetService Assets => new(Db, Me, Scope, Audit, Storage, Clock);

    private AssetChangeService Changes => new(
        Db, Me, Scope, Assets, new FacilityService(Db, Scope, Audit, Clock, Me, Storage), Notifications, Audit, Storage,
        new PlanAutoAdd(Db, Notifications, Audit, Generator, Clock), Clock);

    private AssetType AcType => Db.AssetTypes.Single(t => t.Code == "AC");

    /// <summary>A monthly plan on the AC of room 501 (with Technician) in Tower A, made by Staff and approved by Manager.</summary>
    private async Task<long> RunningPlanAsync(bool autoAdd = true)
    {
        As(Staff);
        var trigger = new TriggerRequest(
            _checklist.Id, CasePriority.Normal, 1m, 1, FrequencyUnit.Month, 3,
            [new TriggerAssetRequest(AcInRoomA.Id, Technician.Id, Today.AddDays(5), Today.AddYears(1))]);
        var plan = await Plans.CreateAsync(new NewPlanRequest("Split AC service", null, Today, null, trigger, autoAdd), default);
        As(Manager);
        await Plans.ApproveAsync(plan.Id, default);
        return plan.Id;
    }

    private static ChangeItemRequest NewAsset(Room room, long typeId, string name, DateOnly? installDate = null, int? quantity = null) =>
        new(AssetChangeKind.AddAsset, "n1", null, null, null, room.Id, null, name, null, typeId, null, false, null,
            Quantity: quantity, InstallDate: installDate);

    /// <summary>The setup request with one new asset, sent by <paramref name="staff"/> and approved by Manager.</summary>
    private async Task<long> ApprovedAssetAsync(ChangeItemRequest line, Staff? staff = null)
    {
        As(staff ?? Staff);
        var list = await Changes.CreateAsync(new ChangeListRequest("New AC", null, [line]), default);
        await Changes.SubmitAsync(list.Id, default);
        As(Manager);
        var approved = await Changes.ApproveAsync(list.Id, default);
        return approved.Items.Single().AssetId!.Value;
    }

    private MaintenanceWorkOrderAsset? RowOf(long assetId) => Db.MaintenanceWorkOrderAssets.SingleOrDefault(r => r.AssetId == assetId);

    // ----- normal -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_NewItemAsset_JoinsTheRunningPlanWithItsTechnicianAndTellsTheStaff()
    {
        var planId = await RunningPlanAsync();

        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new"));

        var row = RowOf(assetId)!;
        Assert.True(row.AutoAdded);
        Assert.Equal(Today.AddMonths(1), row.StartTime); // no install day: one period from today
        Assert.Equal(Today.AddYears(1), row.EndTime);    // ends with the plan's other rows
        Assert.Equal(Technician.Id, row.TechnicianId);
        As(Staff);
        var plan = await Plans.GetAsync(planId, default);
        Assert.Equal(TriggerStatus.Active, plan.Status); // no new approval
        Assert.True(plan.AutoAddAssets);
        Assert.True(plan.Triggers.Single().Assets.Single(a => a.AssetId == assetId).AutoAdded);
        Assert.Contains(Db.Notifications, n => n.UserId == Staff.Id && n.Details == $"{Asset.CodeOf(assetId)} added to plan \"Split AC service\".");
        Assert.Contains(Db.AuditLogs, a => a.TargetType == AuditTarget.MaintenancePlan && a.TargetId == planId && a.AccountId == Manager.Id
                                           && a.NewValue!.Contains("auto add asset"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_InstallDayLongAgo_FirstDueIsRolledForwardOnThePlanRhythm()
    {
        await RunningPlanAsync();

        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new", new DateOnly(2026, 8, 10)));

        Assert.Equal(new DateOnly(2026, 11, 10), RowOf(assetId)!.StartTime); // 09-10 and 10-10 are past
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task AssetDetail_AutoAddedAsset_ShowsItsPlanAndNextDueDay()
    {
        var planId = await RunningPlanAsync();
        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new"));
        As(Staff);

        var detail = await Assets.GetAsync(assetId, default);

        var plan = Assert.Single(detail.Plans!);
        Assert.Equal((planId, "Split AC service", Today.AddMonths(1), true), (plan.PlanId, plan.PlanName, plan.NextDueDate, plan.AutoAdded));
        Assert.Equal("tech", plan.TechnicianName);
        As(Admin);
        Assert.Null((await Assets.GetAsync(assetId, default)).Plans);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task UpdatePlan_OnlyTheSwitch_KeepsTheApproval()
    {
        var planId = await RunningPlanAsync();
        As(Staff);
        var plan = await Plans.GetAsync(planId, default);

        var saved = await Plans.UpdateAsync(planId, new PlanRequest(plan.Name, plan.Description, plan.StartDate, plan.EndDate, false), default);

        Assert.Equal((TriggerStatus.Active, false), (saved.Status, saved.AutoAddAssets));
        Assert.Contains(Db.AuditLogs, a => a.TargetId == planId && a.NewValue!.Contains("auto add off"));
        // A client that does not send the switch keeps it as it is.
        var again = await Plans.UpdateAsync(planId, new PlanRequest(plan.Name, plan.Description, plan.StartDate, plan.EndDate), default);
        Assert.False(again.AutoAddAssets);
    }

    // ----- abnormal -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_SwitchOff_TheAssetIsNotAdded()
    {
        await RunningPlanAsync(autoAdd: false);

        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new"));

        Assert.Null(RowOf(assetId));
        Assert.DoesNotContain(Db.Notifications, n => n.Details.Contains("added to plan"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_AssetInAnotherBuilding_IsNotAddedToThePlan()
    {
        await RunningPlanAsync();
        Db.ManagerBuildingAssignments.Add(new ManagerBuildingAssignment { ManagerId = Manager.Id, BuildingId = RoomB.Floor.BuildingId });
        await Db.SaveChangesAsync();

        var assetId = await ApprovedAssetAsync(NewAsset(RoomB, AcType.Id, "AC 301 new"), StaffB);

        Assert.Null(RowOf(assetId));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_Lot_NeverGoesIntoAPlan()
    {
        // A plan row of a lot type can only be old data (plans refuse lots): even then a new lot does not join it.
        var lights = new AssetType
        {
            Category = new AssetCategory { Code = "ELEC", CategoryName = "Electrical" }, Code = "LIGHT", Name = "Ceiling light",
            Tracking = AssetTracking.Bulk,
        };
        var oldLot = new Asset { Room = CorridorA, Type = lights, Name = "Corridor lights", Quantity = 40 };
        Db.AddRange(lights, oldLot);
        await Db.SaveChangesAsync();
        var planId = await RunningPlanAsync();
        var plan = Db.MaintenanceTriggers.Single(p => p.Id == planId);
        plan.Details.Add(new MaintenanceWorkOrderDetail
        {
            AssetTypeId = lights.Id, ChecklistId = _checklist.Id, PriorityLevelId = Db.PriorityLevels.First().Id,
            Assets = [new MaintenanceWorkOrderAsset { AssetId = oldLot.Id, StartTime = Today.AddDays(5) }],
        });
        await Db.SaveChangesAsync();

        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, lights.Id, "Room 502 lights", quantity: 12));

        Assert.Null(RowOf(assetId));
    }

    // ----- boundary -----

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_DueDayFallsOnToday_KeepsTodayAndMakesTheWorkOrderAtOnce()
    {
        await RunningPlanAsync();

        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new", new DateOnly(2026, 9, 28)));

        var row = RowOf(assetId)!;
        Assert.Equal(Today, row.StartTime); // 09-28 + 1 month = today: not in the past
        Assert.Equal(Today, row.LastDueDate);
        Assert.Contains(Db.Cases, c => c.AssetId == assetId && c.TriggerWorkOrderId != null && c.AssignedTechnicianId == Technician.Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_DueDayWasYesterday_MovesOnePeriodLater()
    {
        await RunningPlanAsync();

        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new", new DateOnly(2026, 9, 27)));

        Assert.Equal(new DateOnly(2026, 11, 27), RowOf(assetId)!.StartTime);
        Assert.DoesNotContain(Db.Cases, c => c.AssetId == assetId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void FirstDueFrom_MonthEnd_DoesNotDrift()
    {
        var trigger = new MaintenanceWorkOrderDetail { Frequency = 1, FrequencyType = FrequencyUnit.Month };

        // 01-31 + 1 month = 02-28 (past), + 2 months = 03-31, not 03-28
        Assert.Equal(new DateOnly(2026, 3, 31), MaintenanceSchedule.FirstDueFrom(new DateOnly(2026, 1, 31), trigger, new DateOnly(2026, 3, 1)));
    }

    // ----- who gets it: the right specialty, the least busy, at random on a tie (team note 23/12) -----

    private void Knows(Technician technician, string specialty)
    {
        var s = Db.Specialties.SingleOrDefault(x => x.Name == specialty) ?? new Specialty { Name = specialty };
        Db.TechnicianSpecialties.Add(new TechnicianSpecialty { Technician = technician, Specialty = s });
        Db.SaveChanges();
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_NewAsset_GoesToTheTechnicianOfItsTradeNotThePlansUsualOne()
    {
        await RunningPlanAsync();
        Knows(Technician, "Plumbing");
        Knows(Technician2, "HVAC");

        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new"));

        Assert.Equal(Technician2.Id, RowOf(assetId)!.TechnicianId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_TwoTechniciansOfTheTrade_TheLessBusyOneGetsIt()
    {
        await RunningPlanAsync(); // Technician already services one asset
        Knows(Technician, "HVAC");
        Knows(Technician2, "HVAC");

        var first = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new"));
        Assert.Equal(Technician2.Id, RowOf(first)!.TechnicianId);

        // now both have one: either may get the next
        var second = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 newer"));
        Assert.Contains(RowOf(second)!.TechnicianId!.Value, new[] { Technician.Id, Technician2.Id });
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_OnlyADeactivatedTechnicianOfTheTrade_FallsBackToThePlansUsualOne()
    {
        await RunningPlanAsync();
        Knows(Technician2, "HVAC");
        Technician2.Status = UserStatus.Deactivated;
        await Db.SaveChangesAsync();

        var assetId = await ApprovedAssetAsync(NewAsset(RoomA2, AcType.Id, "AC 502 new"));

        Assert.Equal(Technician.Id, RowOf(assetId)!.TechnicianId);
    }
}
