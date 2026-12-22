using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Maintenance;
using SmartMaint.Api.Modules.Maintenance.Dtos;
using SmartMaint.Api.Modules.Notifications;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Maintenance;

/// <summary>
/// Audit 22/12, F2: what a plan does with late approvals, overlapping runs, long names, an open earlier work order, a
/// changed checklist, a new asset while it waits, and a page opened before someone else's change.
/// The clock is 2026-10-28 15:00 in Vietnam.
/// </summary>
public sealed class PlanRuleTests : CaseTestBase
{
    private static readonly DateOnly Today = new(2026, 10, 28);

    private readonly CaseChecklist _checklist = new()
    {
        Name = "Split AC monthly service",
        Tasks = [new ChecklistTask { Name = "Clean the filters" }, new ChecklistTask { Name = "Check the drain pipe" }],
    };

    public PlanRuleTests()
    {
        Db.CaseChecklists.Add(_checklist);
        Db.SaveChanges();
    }

    private AuditService Audit => new(Db, Me, Clock);
    private MaintenanceGenerator Generator => new(Db, Notifications, Clock);
    private MaintenancePlanService Plans => new(Db, Me, new BuildingScope(Db, Me), Notifications, Audit, Generator, Clock);
    private ChecklistService Checklists => new(Db, Audit);
    private PlanAutoAdd AutoAdd => new(Db, Notifications, Audit, Generator, Clock);
    private Asset Ac502 => Db.Assets.Single(a => a.Name == "AC 502");
    private IQueryable<Case> WorkOrders => Db.Cases.Where(c => c.TriggerWorkOrderId != null);

    private TriggerRequest Trigger(DateOnly start, FrequencyUnit unit = FrequencyUnit.Month, int leadDays = 3, params Asset[] assets) => new(
        _checklist.Id, CasePriority.Normal, 1m, 1, unit, leadDays,
        (assets.Length == 0 ? [AcInRoomA] : assets)
            .Select(a => new TriggerAssetRequest(a.Id, Technician.Id, start, Today.AddYears(1))).ToList());

    private async Task<PlanDetailResponse> PendingPlanAsync(TriggerRequest trigger, string name = "Split AC service")
    {
        As(Staff);
        return await Plans.CreateAsync(new NewPlanRequest(name, null, Today, null, trigger), default);
    }

    private async Task<PlanDetailResponse> ActivePlanAsync(TriggerRequest trigger, string name = "Split AC service")
    {
        var plan = await PendingPlanAsync(trigger, name);
        As(Manager);
        return await Plans.ApproveAsync(plan.Id, default);
    }

    /// <summary>What the trigger form sends for a saved trigger, unchanged.</summary>
    private static TriggerRequest TriggerOf(PlanTriggerResponse t) => new(
        t.ChecklistId, t.Priority, t.EstimatedHours, t.Frequency, t.FrequencyType, t.LeadDays,
        t.Assets.Select(a => new TriggerAssetRequest(a.AssetId, a.Technician?.Id, a.StartDate, a.EndDate!.Value)).ToList(),
        t.AssetTypeId);

    // ----- due days -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_DailyPlanThreeDaysAhead_MakesTheWorkOrdersOfAllFourDays()
    {
        await ActivePlanAsync(Trigger(Today, FrequencyUnit.Day));

        Assert.Equal(
            [Today, Today.AddDays(1), Today.AddDays(2), Today.AddDays(3)],
            WorkOrders.OrderBy(c => c.Id).Select(c => c.PlanDueDate!.Value).ToList());
        Assert.Equal(0, await Generator.RunOnceAsync(default));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_AfterTheFirstDueDay_SkipsItAndMakesNothingOverdue()
    {
        var plan = await PendingPlanAsync(Trigger(Today.AddDays(2)));
        Clock.Now = Clock.Now.AddDays(12);

        As(Manager);
        var approved = await Plans.ApproveAsync(plan.Id, default);

        Assert.Empty(WorkOrders);
        Assert.Equal(Today.AddDays(2).AddMonths(1), approved.NextDueDate); // the fixed schedule goes on
        Assert.Contains(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("Skipped 1 due day"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_OnTheDueDay_StillMakesItsWorkOrder()
    {
        var plan = await PendingPlanAsync(Trigger(Today.AddDays(2)));
        Clock.Now = Clock.Now.AddDays(2);

        As(Manager);
        await Plans.ApproveAsync(plan.Id, default);

        var workOrder = Assert.Single(WorkOrders);
        Assert.Equal(Today.AddDays(2), workOrder.PlanDueDate);
        Assert.True(workOrder.DueAt > Clock.Now);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_AfterMidnightInVietnam_SkipsYesterdayThere()
    {
        var plan = await PendingPlanAsync(Trigger(Today));
        Clock.Now = new DateTimeOffset(2026, 10, 28, 18, 0, 0, TimeSpan.Zero); // 29/10 01:00 in Vietnam

        As(Manager);
        await Plans.ApproveAsync(plan.Id, default);

        Assert.Empty(WorkOrders);
    }

    // ----- one work order per asset and due day -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Generator_TwoRunsOverlap_OnlyOneMakesTheWorkOrder()
    {
        await ActivePlanAsync(Trigger(Today.AddDays(10)));
        Clock.Now = Clock.Now.AddDays(8);

        // The other server's run, on its own connection to the same store, between this run's read and its save.
        await using var otherDb = new AppDbContext((DbContextOptions<AppDbContext>)Db.GetService<IDbContextOptions>());
        var otherMade = -1;
        Db.SavingChanges += (_, _) =>
        {
            if (otherMade < 0 && Db.ChangeTracker.Entries<Case>().Any(e => e.State == EntityState.Added))
            {
                otherMade = 0;
                otherMade = new MaintenanceGenerator(otherDb, new NotificationService(otherDb, Me, Clock), Clock)
                    .RunOnceAsync(default).GetAwaiter().GetResult();
            }
        };

        Assert.Equal(0, await Generator.RunOnceAsync(default));

        // 0 = this run's save was refused (the plan's version moved). Postgres rolls all of it back; the in-memory database
        // has no transactions, so the number of rows is not checked here.
        Assert.Equal(1, otherMade);
        Assert.Equal(0, await Generator.RunOnceAsync(default));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Generator_AssetRemovedAndAddedAgainForTheSameDay_MakesNoSecondWorkOrder()
    {
        var plan = await ActivePlanAsync(Trigger(Today.AddDays(2), FrequencyUnit.Month, 3, AcInRoomA, Ac502));
        var both = TriggerOf(plan.Triggers.Single());
        As(Staff);
        await Plans.UpdateTriggerAsync(plan.Id, plan.Triggers.Single().Id,
            both with { Assets = both.Assets.Where(a => a.AssetId == AcInRoomA.Id).ToList() }, default);
        await Plans.UpdateTriggerAsync(plan.Id, plan.Triggers.Single().Id, both, default);
        As(Manager);
        await Plans.ApproveAsync(plan.Id, default);

        Assert.Single(WorkOrders.Where(c => c.AssetId == Ac502.Id));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void WorkOrders_HaveAUniqueIndexOnTriggerAssetAndDueDay()
    {
        var index = Db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Case))!.GetIndexes()
            .Single(i => i.GetDatabaseName() == "ux_cases_trigger_asset_plan_due_date");

        Assert.True(index.IsUnique);
        Assert.Equal(["TriggerWorkOrderId", "AssetId", "PlanDueDate"], index.Properties.Select(p => p.Name));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Reassign_StartedWorkOrder_TheNewCaseKeepsThePlanDueDay()
    {
        await ActivePlanAsync(Trigger(Today.AddDays(2)));
        var id = WorkOrders.Single().Id;
        As(Technician);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        As(Staff);

        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);

        Assert.Equal(Today.AddDays(2), WorkOrders.Single(c => c.PreviousCaseId == id).PlanDueDate);
    }

    // ----- earlier work order still open (F2 step 7) -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Generator_LastPeriodStillOpen_MakesTheNextOneAndAsksTheStaff()
    {
        await ActivePlanAsync(Trigger(Today.AddDays(2), FrequencyUnit.Week));
        var first = WorkOrders.Single();
        Clock.Now = Clock.Now.AddDays(7);

        Assert.Equal(1, await Generator.RunOnceAsync(default));

        Assert.Contains(Db.Notifications, n => n.UserId == Staff.Id && n.CaseId != first.Id
            && n.Details.Contains($"is still open ({Case.CodeOf(first.Id)})") && n.Details.Contains("move the deadline or cancel"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Generator_EarlierWorkOrderNotPastItsDay_NoWarning()
    {
        await ActivePlanAsync(Trigger(Today, FrequencyUnit.Day)); // today and the next three days, all open

        Assert.DoesNotContain(Db.Notifications, n => n.Details.Contains("still open"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Generator_JobMissedTheDueDay_DoesNotWarnAboutTheWorkOrderItJustMade()
    {
        await ActivePlanAsync(Trigger(Today.AddDays(10), FrequencyUnit.Week));
        Clock.Now = Clock.Now.AddDays(11); // the job was down on the due day

        Assert.Equal(1, await Generator.RunOnceAsync(default));

        Assert.DoesNotContain(Db.Notifications, n => n.Details.Contains("still open"));
    }

    // ----- names and failures -----

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Generator_PlanNameOf120Characters_TheTitleFitsItsColumn()
    {
        await ActivePlanAsync(Trigger(Today.AddDays(2)), new string('a', 120));

        var title = Assert.Single(WorkOrders).Title;
        Assert.Equal(Case.TitleMaxLength, title.Length);
        Assert.StartsWith("Preventive: aaa", title);
        Assert.Equal(new string('b', 120), Case.FitTitle(new string('b', 120)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Generator_OnePlanFails_TheNextPlanStillGetsItsWorkOrders()
    {
        await ActivePlanAsync(Trigger(Today.AddDays(10)), "Broken plan");
        await ActivePlanAsync(Trigger(Today.AddDays(10), assets: Ac502), "Good plan");
        Clock.Now = Clock.Now.AddDays(8);
        Db.SavingChanges += (_, _) =>
        {
            if (Db.ChangeTracker.Entries<Case>().Any(e => e.State == EntityState.Added && e.Entity.Title.Contains("Broken")))
            {
                throw new DbUpdateException("value too long");
            }
        };

        Assert.Equal(1, await Generator.RunOnceAsync(default));

        Assert.Equal("Preventive: Good plan", Assert.Single(WorkOrders).Title);
    }

    // ----- checklists -----

    [Theory]
    [InlineData(TriggerStatus.PendingApproval)]
    [InlineData(TriggerStatus.Active)]
    [InlineData(TriggerStatus.Paused)]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task SaveChecklist_UsedByAPlanThatRunsOrWaits_IsRefused(TriggerStatus status)
    {
        var plan = await PendingPlanAsync(Trigger(Today.AddDays(10)));
        Db.MaintenanceTriggers.Single(p => p.Id == plan.Id).Status = status;
        await Db.SaveChangesAsync();

        As(StaffB); // staff of another building (rbac-5)
        var error = await ErrorCodeAsync(() => Checklists.SaveAsync(
            _checklist.Id, new ChecklistRequest(_checklist.Name, null, [new ChecklistItemRequest("Only one item")]), default));

        Assert.Equal("maintenance.checklist_locked", error);
        Assert.Equal(2, Db.ChecklistTasks.Count(t => t.ChecklistId == _checklist.Id));
        Assert.True((await Checklists.ListAsync(default)).Single().Locked);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task SaveChecklist_CopyOfALockedOne_Works()
    {
        await ActivePlanAsync(Trigger(Today.AddDays(10)));
        As(Staff);

        var copy = await Checklists.SaveAsync(
            null, new ChecklistRequest("Split AC monthly service 2", null, [new ChecklistItemRequest("Clean the filters")]), default);

        Assert.False(copy.Locked);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SaveChecklist_OnlyOnAnArchivedPlan_CanBeEdited()
    {
        var plan = await PendingPlanAsync(Trigger(Today.AddDays(10)));
        await Plans.ArchiveAsync(plan.Id, default);

        var saved = await Checklists.SaveAsync(
            _checklist.Id, new ChecklistRequest(_checklist.Name, null, [new ChecklistItemRequest("Only one item")]), default);

        Assert.Single(saved.Tasks);
    }

    // ----- new assets -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task AutoAdd_PlanWaitsForReapproval_TheAssetIsInThePlanOnceApproved()
    {
        var plan = await ActivePlanAsync(Trigger(Today.AddDays(10)));
        As(Staff);
        plan = await Plans.UpdateAsync(plan.Id, new PlanRequest("New name", null, plan.StartDate, plan.EndDate), default);
        Assert.Equal(TriggerStatus.PendingApproval, plan.Status);

        As(Manager);
        Assert.Equal([plan.Id], await AutoAdd.AddNewAssetsAsync([Ac502.Id], default));
        await Db.SaveChangesAsync();
        await AutoAdd.MakeDueWorkOrdersAsync([plan.Id], default);
        Assert.Empty(WorkOrders); // not before the approval

        Assert.Equal("data.changed", await ErrorCodeAsync(() => Plans.ApproveAsync(plan.Id, default, plan.Version))); // row not seen yet
        var approved = await Plans.ApproveAsync(plan.Id, default, (await Plans.GetAsync(plan.Id, default)).Version);
        Assert.Equal(2, approved.AssetCount);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task AutoAdd_ArchivedPlan_StaysAsItIs()
    {
        var plan = await PendingPlanAsync(Trigger(Today.AddDays(10)));
        await Plans.ArchiveAsync(plan.Id, default);

        Assert.Empty(await AutoAdd.AddNewAssetsAsync([Ac502.Id], default));
    }

    // ----- version -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task ApproveOrReject_PlanChangedAfterReading_IsRefused()
    {
        var read = await PendingPlanAsync(Trigger(Today.AddDays(10)));
        As(Staff);
        var trigger = read.Triggers.Single();
        await Plans.UpdateTriggerAsync(read.Id, trigger.Id, TriggerOf(trigger) with { FrequencyType = FrequencyUnit.Week }, default);

        As(Manager);
        Assert.Equal("data.changed", await ErrorCodeAsync(() => Plans.ApproveAsync(read.Id, default, read.Version)));
        Assert.Equal("data.changed", await ErrorCodeAsync(
            () => Plans.RejectAsync(read.Id, new RejectPlanRequest("Monthly is too often", read.Version), default)));

        var now = await Plans.GetAsync(read.Id, default);
        Assert.Equal(TriggerStatus.Active, (await Plans.ApproveAsync(read.Id, default, now.Version)).Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Edit_WithAnOldForm_IsRefusedEverywhere()
    {
        var read = await PendingPlanAsync(Trigger(Today.AddDays(10)));
        var form = new PlanRequest("First name", null, read.StartDate, read.EndDate, Version: read.Version);
        await Plans.UpdateAsync(read.Id, form, default);
        var trigger = read.Triggers.Single();

        Assert.Equal("data.changed", await ErrorCodeAsync(() => Plans.UpdateAsync(read.Id, form with { Name = "Second name" }, default)));
        Assert.Equal("data.changed", await ErrorCodeAsync(
            () => Plans.UpdateTriggerAsync(read.Id, trigger.Id, TriggerOf(trigger) with { LeadDays = 1, Version = read.Version }, default)));
        Assert.Equal("data.changed", await ErrorCodeAsync(
            () => Plans.AddTriggerAsync(read.Id, Trigger(Today, assets: Ac502) with { Version = read.Version }, default)));
        Assert.Equal("data.changed", await ErrorCodeAsync(
            () => Plans.DeleteTriggerAsync(read.Id, trigger.Id, default, read.Version)));
        Assert.Equal("First name", (await Plans.GetAsync(read.Id, default)).Name);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task HourlyRun_NothingDue_KeepsTheVersionOfAnOpenForm()
    {
        var read = await ActivePlanAsync(Trigger(Today.AddDays(10)));
        Clock.Now = Clock.Now.AddHours(1);

        await Generator.RunOnceAsync(default);

        Assert.Equal(read.Version, (await Plans.GetAsync(read.Id, default)).Version);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_WithoutAVersion_StillWorks()
    {
        var read = await PendingPlanAsync(Trigger(Today.AddDays(10)));
        As(Manager);

        Assert.Equal(TriggerStatus.Active, (await Plans.ApproveAsync(read.Id, default)).Status);
    }
}
