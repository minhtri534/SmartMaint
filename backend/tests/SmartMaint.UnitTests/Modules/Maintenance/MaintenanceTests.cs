using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Maintenance;
using SmartMaint.Api.Modules.Maintenance.Dtos;
using SmartMaint.Api.Modules.Maintenance.Validators;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Maintenance;

/// <summary>F2: schedule, plans (approval E10), the generator job, checklist work on the generated work orders.</summary>
public sealed class MaintenanceTests : CaseTestBase
{
    private readonly CaseChecklist _acChecklist;

    public MaintenanceTests()
    {
        _acChecklist = new CaseChecklist
        {
            Name = "Split AC monthly service",
            Tasks = [new ChecklistTask { Name = "Clean the filters" }, new ChecklistTask { Name = "Check the drain pipe" }],
        };
        Db.CaseChecklists.Add(_acChecklist);
        Db.SaveChanges();
    }

    private MaintenancePlanService Plans =>
        new(Db, Me, new BuildingScope(Db, Me), Notifications, new SmartMaint.Api.Modules.Audit.AuditService(Db, Me, Clock), Generator, Clock);
    private MaintenanceGenerator Generator => new(Db, Notifications, Clock);
    private DateOnly Today => DateOnly.FromDateTime(Clock.Now.ToOffset(TimeSpan.FromHours(7)).DateTime);

    /// <summary>A plan from today with no end, and one trigger: every month from the day after tomorrow.</summary>
    private NewPlanRequest NewPlan(params Asset[] assets) =>
        new("Split AC service", null, Today, null, NewTrigger(1, FrequencyUnit.Month, assets));

    /// <summary>Each asset row (Leader 01/12): from the day after tomorrow to a year from today, with Technician.</summary>
    private TriggerRequest NewTrigger(int every, FrequencyUnit unit, params Asset[] assets) => new(
        _acChecklist.Id, CasePriority.Normal, 1.5m, every, unit, 3,
        assets.Select(a => new TriggerAssetRequest(a.Id, Technician.Id, Today.AddDays(2), Today.AddYears(1))).ToList());

    /// <summary>The same trigger with every asset row starting on <paramref name="start"/>.</summary>
    private static TriggerRequest Starting(TriggerRequest r, DateOnly start) =>
        r with { Assets = r.Assets.Select(a => a with { StartDate = start }).ToList() };

    /// <summary>The same new plan ending on <paramref name="end"/>, its asset rows too.</summary>
    private static NewPlanRequest Ending(NewPlanRequest r, DateOnly end) => r with
    {
        EndDate = end,
        Trigger = r.Trigger with { Assets = r.Trigger.Assets.Select(a => a with { EndDate = end }).ToList() },
    };

    /// <summary>What the plan form sends for a saved plan, unchanged.</summary>
    private static PlanRequest PlanOf(PlanDetailResponse p) => new(p.Name, p.Description, p.StartDate, p.EndDate);

    /// <summary>What the trigger form sends for a saved trigger, unchanged.</summary>
    private static TriggerRequest TriggerOf(PlanTriggerResponse t) => new(
        t.ChecklistId, t.Priority, t.EstimatedHours, t.Frequency, t.FrequencyType, t.LeadDays,
        t.Assets.Select(a => new TriggerAssetRequest(a.AssetId, a.Technician?.Id, a.StartDate, a.EndDate!.Value)).ToList(),
        t.AssetTypeId);

    private Asset AcInRoomA2 => Db.Assets.Single(a => a.Name == "AC 502");

    /// <summary>A plan made by Staff (plus any extra triggers) and approved by Manager.</summary>
    private async Task<long> ActivePlanAsync(NewPlanRequest? request = null, params TriggerRequest[] extra)
    {
        As(Staff);
        var plan = await Plans.CreateAsync(request ?? NewPlan(AcInRoomA), default);
        foreach (var trigger in extra)
        {
            await Plans.AddTriggerAsync(plan.Id, trigger, default);
        }

        As(Manager);
        await Plans.ApproveAsync(plan.Id, default);
        return plan.Id;
    }

    // ----- schedule -----

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Schedule_DueExactlyLeadDaysAhead_IsMadeAndOneDayEarlierIsNot()
    {
        var trigger = new MaintenanceWorkOrderDetail { Frequency = 1, FrequencyType = FrequencyUnit.Month, LeadDays = 3 };
        var asset = new MaintenanceWorkOrderAsset { StartTime = new DateOnly(2026, 11, 10) };

        Assert.Null(MaintenanceSchedule.DueToGenerate(asset, trigger, new DateOnly(2026, 11, 6)));
        Assert.Equal(new DateOnly(2026, 11, 10), MaintenanceSchedule.DueToGenerate(asset, trigger, new DateOnly(2026, 11, 7)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void Schedule_MissedPeriods_OnlyTheLatestIsMade()
    {
        var trigger = new MaintenanceWorkOrderDetail { Frequency = 1, FrequencyType = FrequencyUnit.Week, LeadDays = 0 };
        var asset = new MaintenanceWorkOrderAsset { StartTime = new DateOnly(2026, 10, 1) };

        Assert.Equal(new DateOnly(2026, 10, 29), MaintenanceSchedule.DueToGenerate(asset, trigger, new DateOnly(2026, 11, 2)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Schedule_EndDay_TheDueDayOnItIsMadeTheNextIsNot()
    {
        var trigger = new MaintenanceWorkOrderDetail { Frequency = 1, FrequencyType = FrequencyUnit.Week, LeadDays = 0 };
        var asset = new MaintenanceWorkOrderAsset
        {
            StartTime = new DateOnly(2026, 11, 1), EndTime = new DateOnly(2026, 11, 8), LastDueDate = new DateOnly(2026, 11, 1),
        };

        Assert.Equal(new DateOnly(2026, 11, 8), MaintenanceSchedule.NextDue(asset, trigger));
        asset.LastDueDate = new DateOnly(2026, 11, 8);
        Assert.Null(MaintenanceSchedule.NextDue(asset, trigger));
    }

    // ----- plans -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task CreatePlan_Staff_WaitsForTheBuildingManager()
    {
        As(Staff);

        var plan = await Plans.CreateAsync(NewPlan(AcInRoomA), default);

        Assert.Equal(TriggerStatus.PendingApproval, plan.Status);
        Assert.Equal(Today, plan.StartDate);
        Assert.Null(plan.EndDate);
        Assert.Equal(Today.AddDays(2), plan.NextDueDate);
        var trigger = Assert.Single(plan.Triggers);
        Assert.Equal(_acChecklist.Id, trigger.ChecklistId); // decision 21: the checklist is the trigger's
        Assert.Equal(CasePriority.Normal, trigger.Priority);
        Assert.Contains(Db.Notifications, n => n.UserId == Manager.Id && n.Details.Contains("waits for your approval"));
        Assert.Contains(Db.AuditLogs, a => a.TargetType == SmartMaint.Api.Entities.Core.AuditTarget.MaintenancePlan && a.AccountId == Staff.Id);
        As(Manager);
        Assert.Equal([PlanAction.Approve, PlanAction.Reject], (await Plans.GetAsync(plan.Id, default)).AllowedActions);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task CreatePlan_AssetOfAnotherBuilding_Throws()
    {
        As(Staff);

        var error = await ErrorCodeAsync(() => Plans.CreateAsync(NewPlan(AcInRoomA, AssetInRoomB), default));

        Assert.Equal("maintenance.several_buildings", error);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task ApprovePlan_ByTheStaffWhoMadeIt_IsNotAllowed()
    {
        As(Staff);
        var plan = await Plans.CreateAsync(NewPlan(AcInRoomA), default);

        Assert.Equal("maintenance.action_not_allowed", await ErrorCodeAsync(() => Plans.ApproveAsync(plan.Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task CreatePlan_FirstDueDayInThePast_Throws()
    {
        As(Staff);
        var request = NewPlan(AcInRoomA);
        request = request with { Trigger = Starting(request.Trigger, Today.AddDays(-3)) };

        Assert.Equal("maintenance.start_in_past", await ErrorCodeAsync(() => Plans.CreateAsync(request, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task RejectPlan_Manager_TellsTheStaffWhy()
    {
        As(Staff);
        var plan = await Plans.CreateAsync(NewPlan(AcInRoomA), default);
        As(Manager);

        var result = await Plans.RejectAsync(plan.Id, new RejectPlanRequest("Monthly is too often for these units"), default);

        Assert.Equal(TriggerStatus.Rejected, result.Status);
        Assert.Contains(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("too often"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdatePlan_StartAfterATriggersFirstDueDay_Throws()
    {
        var id = await ActivePlanAsync();
        As(Staff);
        var plan = await Plans.GetAsync(id, default);

        // the trigger's first due day is today + 2: the plan cannot start after it
        var code = await ErrorCodeAsync(() => Plans.UpdateAsync(id, PlanOf(plan) with { StartDate = Today.AddDays(5) }, default));

        Assert.Equal("maintenance.trigger_outside_plan", code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task UpdatePlan_NothingChanged_KeepsTheApproval()
    {
        var id = await ActivePlanAsync();
        As(Staff);

        var saved = await Plans.UpdateAsync(id, PlanOf(await Plans.GetAsync(id, default)), default);

        Assert.Equal(TriggerStatus.Active, saved.Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task UpdatePlan_NewTitle_GoesBackToApproval()
    {
        var id = await ActivePlanAsync();
        As(Staff);

        var saved = await Plans.UpdateAsync(id, PlanOf(await Plans.GetAsync(id, default)) with { Name = "Split AC quarterly" }, default);

        Assert.Equal(TriggerStatus.PendingApproval, saved.Status);
        Assert.Equal("Split AC quarterly", saved.Name);
    }

    // ----- triggers (decision 21, 01/12: edited apart from the plan, each with its own checklist) -----

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task EditTrigger_ApprovedPlan_GoesBackToApprovalAndKeepsTheSchedule()
    {
        var id = await ActivePlanAsync();
        await Generator.RunOnceAsync(default);
        As(Staff);
        var trigger = Assert.Single((await Plans.GetAsync(id, default)).Triggers);

        var edited = await Plans.UpdateTriggerAsync(id, trigger.Id, TriggerOf(trigger) with { Frequency = 2 }, default);

        Assert.Equal(TriggerStatus.PendingApproval, edited.Status);
        Assert.Equal(Today.AddDays(2), Assert.Single(Assert.Single(edited.Triggers).Assets).LastDueDate);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task EditTrigger_RunningForMonths_KeepsItsOldFirstDueDay()
    {
        var id = await ActivePlanAsync();
        As(Staff);
        var trigger = Assert.Single((await Plans.GetAsync(id, default)).Triggers);
        Clock.Now = Clock.Now.AddMonths(3);

        var edited = await Plans.UpdateTriggerAsync(id, trigger.Id, TriggerOf(trigger) with { LeadDays = 5 }, default);

        Assert.Equal(5, Assert.Single(edited.Triggers).LeadDays);
    }

    // ----- pause / resume (BM02 SR-27) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Pause_ActivePlan_NoWorkOrderUntilResumed()
    {
        var request = NewPlan(AcInRoomA);
        var id = await ActivePlanAsync(request with { Trigger = Starting(request.Trigger, Today.AddDays(10)) });
        As(Staff);

        var paused = await Plans.PauseAsync(id, default);
        Assert.Equal(TriggerStatus.Paused, paused.Status);
        Assert.Equal([PlanAction.Edit, PlanAction.Resume, PlanAction.Archive], paused.AllowedActions);
        Clock.Now = Clock.Now.AddDays(8);
        Assert.Equal(0, await Generator.RunOnceAsync(default)); // due in 2 days, lead 3: would be made today

        var resumed = await Plans.ResumeAsync(id, default);
        Assert.Equal(TriggerStatus.Active, resumed.Status);
        Assert.Equal(1, Db.Cases.Count(c => c.TriggerWorkOrderId != null)); // resuming ran the plan at once (Leader 09/12)
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task PauseResume_WrongStateOrRole_NotAllowed()
    {
        var id = await ActivePlanAsync();

        As(Manager);
        Assert.Equal("maintenance.action_not_allowed", await ErrorCodeAsync(() => Plans.PauseAsync(id, default)));
        As(Staff);
        Assert.Equal("maintenance.action_not_allowed", await ErrorCodeAsync(() => Plans.ResumeAsync(id, default)));
        await Plans.PauseAsync(id, default);
        Assert.Equal("maintenance.action_not_allowed", await ErrorCodeAsync(() => Plans.PauseAsync(id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Resume_AfterMonthsPaused_SkipsTheMissedDueDays()
    {
        var id = await ActivePlanAsync();
        As(Staff);
        await Plans.PauseAsync(id, default);
        Clock.Now = Clock.Now.AddMonths(3);

        await Plans.ResumeAsync(id, default);

        // No work order for a day already gone: the first due day after resuming is today or later. Resuming runs the
        // plan at once, so that day may already have its work order (then it is the row's last due day).
        var asset = await Db.MaintenanceWorkOrderAssets.Include(a => a.WorkOrderDetail).SingleAsync();
        var today = DateOnly.FromDateTime(Clock.Now.UtcDateTime);
        var next = asset.LastDueDate is { } last && last >= today ? last : MaintenanceSchedule.NextDue(asset, asset.WorkOrderDetail);
        Assert.NotNull(next);
        Assert.True(next >= DateOnly.FromDateTime(Clock.Now.UtcDateTime), $"next due {next} is in the past");
        Assert.True(next < DateOnly.FromDateTime(Clock.Now.UtcDateTime).AddMonths(1), $"next due {next} skipped a period too many");
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Plan_TwoTriggers_EachMakesWorkOrdersOnItsOwnScheduleAndChecklist()
    {
        var filters = new CaseChecklist
        {
            Name = "Split AC quarterly deep clean", Tasks = [new ChecklistTask { Name = "Wash the coil" }],
        };
        Db.CaseChecklists.Add(filters);
        await Db.SaveChangesAsync();
        var second = Starting(
            NewTrigger(3, FrequencyUnit.Month, AcInRoomA2) with { ChecklistId = filters.Id, Priority = CasePriority.High },
            Today.AddDays(10));
        var id = await ActivePlanAsync(NewPlan(AcInRoomA), second);

        Assert.Equal(1, Db.Cases.Count(c => c.TriggerWorkOrderId != null)); // approving made AC 501 (due in 2 days); AC 502 is due in 10
        Clock.Now = Clock.Now.AddDays(8);
        Assert.Equal(1, await Generator.RunOnceAsync(default));

        As(Staff);
        var plan = await Plans.GetAsync(id, default);
        Assert.Equal(2, plan.Triggers.Count);
        Assert.Equal([new PlanEvery(1, FrequencyUnit.Month), new PlanEvery(3, FrequencyUnit.Month)], plan.Every);
        var workOrders = await Plans.WorkOrdersAsync(id, default);
        Assert.Equal(plan.Triggers.Select(t => t.Id).Reverse(), workOrders.Select(w => w.TriggerId)); // newest due first
        Assert.Equal(2, plan.WorkOrderCount);
        Assert.All(plan.Triggers, t => Assert.Equal(1, t.WorkOrderCount));
        // the second trigger's own checklist (one item) and urgency
        var deepClean = Db.Cases.Single(c => c.AssetId == AcInRoomA2.Id && c.TriggerWorkOrderId != null);
        Assert.Equal(1, Db.CaseTasks.Count(t => t.CaseId == deepClean.Id));
        Assert.Equal(CasePriority.High, Db.PriorityLevels.Single(p => p.Id == deepClean.PriorityLevelId).Code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task AddTrigger_AssetAlreadyInAnotherTrigger_Throws()
    {
        As(Staff);
        var plan = await Plans.CreateAsync(NewPlan(AcInRoomA), default);

        var code = await ErrorCodeAsync(() => Plans.AddTriggerAsync(plan.Id, NewTrigger(1, FrequencyUnit.Year, AcInRoomA), default));

        Assert.Equal("maintenance.asset_in_another_trigger", code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Validator_SameAssetTwiceInATrigger_IsInvalid()
    {
        var request = NewTrigger(1, FrequencyUnit.Month, AcInRoomA, AcInRoomA);

        var result = new TriggerRequestValidator().Validate(request);

        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("listed twice"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Validator_NewPlan_FirstDueDayOnTheEndDateIsValidTheDayAfterIsNot()
    {
        var onEnd = Ending(NewPlan(AcInRoomA), Today.AddDays(2));
        var afterEnd = onEnd with { EndDate = Today.AddDays(1) };

        Assert.True(new NewPlanRequestValidator().Validate(onEnd).IsValid);
        Assert.Contains(new NewPlanRequestValidator().Validate(afterEnd).Errors, e => e.ErrorMessage.Contains("after the plan ends"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task ExtendPlan_OnlyTheEndDateMoved_KeepsRunningWithoutApproval()
    {
        // One due day only (the plan ends on the first due day): after its work order nothing is left to make.
        var id = await ActivePlanAsync(Ending(NewPlan(AcInRoomA), Today.AddDays(2)));
        await Generator.RunOnceAsync(default);
        As(Staff);
        var expired = await Plans.GetAsync(id, default);
        Assert.True(expired.Expired);
        Assert.Null(expired.NextDueDate);

        var extended = await Plans.UpdateAsync(id, PlanOf(expired) with { EndDate = Today.AddMonths(6) }, default);

        Assert.Equal(TriggerStatus.Active, extended.Status);
        Assert.False(extended.Expired);
        Assert.Equal(Today.AddDays(2).AddMonths(1), extended.NextDueDate);
        Assert.Contains(Db.Notifications, n => n.UserId == Manager.Id && n.Details.Contains("keeps running"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task ArchivePlan_Staff_LocksItAndMakesNoMoreWorkOrders()
    {
        var id = await ActivePlanAsync();
        As(Staff);

        var archived = await Plans.ArchiveAsync(id, default);

        Assert.Equal(TriggerStatus.Archived, archived.Status);
        Assert.NotNull(archived.ArchivedAt);
        Assert.Empty(archived.AllowedActions);
        Assert.Equal(0, await Generator.RunOnceAsync(default));
        Assert.Equal("maintenance.action_not_allowed",
            await ErrorCodeAsync(() => Plans.UpdateAsync(id, PlanOf(archived), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task DeleteTrigger_ThatMadeWorkOrders_Throws()
    {
        var id = await ActivePlanAsync(NewPlan(AcInRoomA), Starting(NewTrigger(1, FrequencyUnit.Year, AcInRoomA2), Today.AddDays(20)));
        await Generator.RunOnceAsync(default); // only AC 501 (trigger 1) is due
        As(Staff);
        var first = (await Plans.GetAsync(id, default)).Triggers[0];

        Assert.Equal("maintenance.trigger_has_work_orders", await ErrorCodeAsync(() => Plans.DeleteTriggerAsync(id, first.Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task DeleteTrigger_TheLastOne_Throws()
    {
        As(Staff);
        var plan = await Plans.CreateAsync(NewPlan(AcInRoomA), default);

        Assert.Equal("maintenance.last_trigger",
            await ErrorCodeAsync(() => Plans.DeleteTriggerAsync(plan.Id, plan.Triggers[0].Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task DeleteTrigger_UnusedOne_RemovesItAndGoesBackToApproval()
    {
        // the second trigger starts in 10 days: approving makes no work order for it, so it can still be deleted
        var id = await ActivePlanAsync(NewPlan(AcInRoomA), Starting(NewTrigger(1, FrequencyUnit.Year, AcInRoomA2), Today.AddDays(10)));
        As(Staff);
        var second = (await Plans.GetAsync(id, default)).Triggers[1];

        var saved = await Plans.DeleteTriggerAsync(id, second.Id, default);

        Assert.Single(saved.Triggers);
        Assert.Equal(TriggerStatus.PendingApproval, saved.Status);
    }

    // ----- asset rows (Leader 01/12: each asset row has its own start, end and technician, like UpKeep) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Trigger_RowsWithOwnStartAndTechnician_EachWorkOrderFollowsItsRow()
    {
        var trigger = NewTrigger(1, FrequencyUnit.Month, AcInRoomA, AcInRoomA2) with
        {
            Assets =
            [
                new TriggerAssetRequest(AcInRoomA.Id, Technician.Id, Today.AddDays(2), Today.AddYears(1)),
                new TriggerAssetRequest(AcInRoomA2.Id, Technician2.Id, Today.AddDays(6), Today.AddYears(1)),
            ],
        };
        await ActivePlanAsync(NewPlan(AcInRoomA) with { Trigger = trigger });

        Assert.Equal(1, Db.Cases.Count(c => c.TriggerWorkOrderId != null)); // approving made AC 501 (due in 2 days, 3 days ahead); AC 502 is due in 6
        Clock.Now = Clock.Now.AddDays(3);
        Assert.Equal(1, await Generator.RunOnceAsync(default));

        var first = Db.Cases.Single(c => c.AssetId == AcInRoomA.Id && c.TriggerWorkOrderId != null);
        var second = Db.Cases.Single(c => c.AssetId == AcInRoomA2.Id && c.TriggerWorkOrderId != null);
        Assert.Equal(Technician.Id, first.AssignedTechnicianId);
        Assert.Equal(Technician2.Id, second.AssignedTechnicianId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task AddTrigger_RowEndsAfterThePlan_Throws()
    {
        As(Staff);
        var plan = await Plans.CreateAsync(Ending(NewPlan(AcInRoomA), Today.AddDays(30)), default);

        // NewTrigger's rows end a year from today, after the plan's end
        var code = await ErrorCodeAsync(() => Plans.AddTriggerAsync(plan.Id, NewTrigger(1, FrequencyUnit.Month, AcInRoomA2), default));

        Assert.Equal("maintenance.trigger_outside_plan", code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Validator_RowEndBeforeItsStart_IsInvalid()
    {
        var request = NewTrigger(1, FrequencyUnit.Month, AcInRoomA) with
        {
            Assets = [new TriggerAssetRequest(AcInRoomA.Id, null, Today.AddDays(5), Today.AddDays(4))],
        };

        var result = new TriggerRequestValidator().Validate(request);

        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("end date cannot be before the start date"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Schedule_TwoRowsOfOneTrigger_EachStopsOnItsOwnEndDayAndWithoutOneNever()
    {
        var trigger = new MaintenanceWorkOrderDetail { Frequency = 1, FrequencyType = FrequencyUnit.Week, LeadDays = 0 };
        var ending = new MaintenanceWorkOrderAsset
        {
            Asset = AcInRoomA, StartTime = new DateOnly(2026, 11, 1), EndTime = new DateOnly(2026, 11, 8), LastDueDate = new DateOnly(2026, 11, 8),
        };
        var endless = new MaintenanceWorkOrderAsset
        {
            Asset = AcInRoomA2, StartTime = new DateOnly(2026, 11, 1), LastDueDate = new DateOnly(2026, 11, 8),
        };
        trigger.Assets.AddRange([ending, endless]);

        Assert.Null(MaintenanceSchedule.NextDue(ending, trigger));
        Assert.Equal(new DateOnly(2026, 11, 15), MaintenanceSchedule.NextDue(endless, trigger));
        Assert.False(MaintenanceSchedule.Expired(trigger)); // one of its rows goes on
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task UpdatePlan_EndMovedEarlier_RowsEndingWithThePlanFollowEarlierRowsKeepTheirs()
    {
        As(Staff);
        var request = Ending(NewPlan(AcInRoomA), Today.AddYears(1));
        request = request with
        {
            Trigger = request.Trigger with
            {
                Assets =
                [
                    new TriggerAssetRequest(AcInRoomA.Id, null, Today.AddDays(2), Today.AddYears(1)),
                    new TriggerAssetRequest(AcInRoomA2.Id, null, Today.AddDays(2), Today.AddDays(60)),
                ],
            },
        };
        var plan = await Plans.CreateAsync(request, default);

        var saved = await Plans.UpdateAsync(plan.Id, PlanOf(plan) with { EndDate = Today.AddDays(90) }, default);

        var rows = Assert.Single(saved.Triggers).Assets.ToDictionary(a => a.AssetId);
        Assert.Equal(Today.AddDays(90), rows[AcInRoomA.Id].EndDate);  // ended with the plan: follows it
        Assert.Equal(Today.AddDays(60), rows[AcInRoomA2.Id].EndDate); // ends earlier: keeps its own
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task EditTrigger_OneRowStartMoved_OnlyThatRowStartsOver()
    {
        var id = await ActivePlanAsync(NewPlan(AcInRoomA, AcInRoomA2));
        Assert.Equal(2, Db.Cases.Count(c => c.TriggerWorkOrderId != null)); // both due the day after tomorrow: made on approval
        As(Staff);
        var trigger = Assert.Single((await Plans.GetAsync(id, default)).Triggers);
        var request = TriggerOf(trigger);
        request = request with
        {
            Assets = request.Assets.Select(a => a.AssetId == AcInRoomA2.Id ? a with { StartDate = Today.AddDays(10) } : a).ToList(),
        };

        var edited = await Plans.UpdateTriggerAsync(id, trigger.Id, request, default);

        var rows = Assert.Single(edited.Triggers).Assets.ToDictionary(a => a.AssetId);
        Assert.Equal(Today.AddDays(2), rows[AcInRoomA.Id].LastDueDate); // untouched row keeps its position
        Assert.Null(rows[AcInRoomA2.Id].LastDueDate);                   // moved row starts over
        Assert.Equal(Today.AddDays(10), rows[AcInRoomA2.Id].NextDueDate);
    }

    // ----- generator -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_FirstDueWithinLeadTime_MakesTheWorkOrderAtOnce()
    {
        As(Staff);
        var plan = await Plans.CreateAsync(NewPlan(AcInRoomA), default); // due in 2 days, lead 3
        As(Manager);

        await Plans.ApproveAsync(plan.Id, default); // no hourly run in between

        var workOrder = Db.Cases.Single(c => c.TriggerWorkOrderId != null);
        Assert.Equal(Technician.Id, workOrder.AssignedTechnicianId);
        Assert.Contains(Db.Notifications, n => n.UserId == Technician.Id && n.Details.Contains("preventive maintenance"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_FirstDueOneDayPastLeadTime_MakesNothingUntilTheHourlyRunReachesIt()
    {
        var request = NewPlan(AcInRoomA);
        await ActivePlanAsync(request with { Trigger = Starting(request.Trigger, Today.AddDays(4)) }); // lead 3

        Assert.Equal(0, Db.Cases.Count(c => c.TriggerWorkOrderId != null));
        Clock.Now = Clock.Now.AddDays(1);
        Assert.Equal(1, await Generator.RunOnceAsync(default));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Reject_PlanWithADueDay_MakesNoWorkOrder()
    {
        As(Staff);
        var plan = await Plans.CreateAsync(NewPlan(AcInRoomA), default);
        As(Manager);

        await Plans.RejectAsync(plan.Id, new RejectPlanRequest("Wrong technician"), default);

        Assert.Equal(0, Db.Cases.Count(c => c.TriggerWorkOrderId != null));
        Assert.Equal(0, await Generator.RunForPlanAsync(plan.Id, default));
    }


    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Generator_ActivePlan_MakesOneAssignedWorkOrderWithTheChecklistOnce()
    {
        await ActivePlanAsync(); // approving already ran the plan (Leader 09/12)

        Assert.Equal(1, Db.Cases.Count(c => c.TriggerWorkOrderId != null));
        Assert.Equal(0, await Generator.RunOnceAsync(default));

        var workOrder = Db.Cases.Single(c => c.TriggerWorkOrderId != null);
        Assert.Equal(CaseStatus.Approved, workOrder.Status); // with the plan's technician (no "Assigned" status)
        Assert.Equal(Technician.Id, workOrder.AssignedTechnicianId);
        Assert.Null(workOrder.RequestingCustomerId);
        Assert.Equal(2, Db.CaseTasks.Count(t => t.CaseId == workOrder.Id && t.Status == CaseTaskStatus.Pending));
        Assert.Contains(Db.Notifications, n => n.UserId == Technician.Id && n.Details.Contains("preventive maintenance"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Generator_PendingPlanOrRetiredAsset_MakesNothing()
    {
        As(Staff);
        await Plans.CreateAsync(NewPlan(AcInRoomA), default);
        Assert.Equal(0, await Generator.RunOnceAsync(default));

        var id = (await Plans.ListAsync(default)).Single().Id;
        As(Manager);
        await Plans.ApproveAsync(id, default);
        AcInRoomA.RetiredAt = Clock.Now;
        await Db.SaveChangesAsync();

        Assert.Equal(0, await Generator.RunOnceAsync(default));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Generator_AssetWithAnOpenCase_WarnsTheStaff()
    {
        await NewCaseAsync(); // open case on room 501; attach it to the AC
        Db.Cases.Single().AssetId = AcInRoomA.Id;
        await Db.SaveChangesAsync();
        await ActivePlanAsync();

        await Generator.RunOnceAsync(default);

        Assert.Contains(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("has an open case"));
    }

    // ----- work on the generated work order -----

    private async Task<long> WorkOrderInProgressAsync()
    {
        await ActivePlanAsync();
        await Generator.RunOnceAsync(default);
        var id = Db.Cases.Single(c => c.TriggerWorkOrderId != null).Id;
        As(Technician);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        return id;
    }

    // ----- urgency of a generated work order (03/12: the due day of a not-started one stays) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Edit_UrgencyOfANotStartedWorkOrder_KeepsThePlanDueDay()
    {
        await ActivePlanAsync();
        await Generator.RunOnceAsync(default);
        var id = Db.Cases.Single(c => c.TriggerWorkOrderId != null).Id;
        var dueDay = Db.Cases.Single(c => c.Id == id).DueAt;
        Assert.NotNull(dueDay);

        var edited = await Sut.EditAsync(id, await EditOfAsync(id) with { Urgency = CasePriority.High }, default);

        Assert.Equal(CasePriority.High, edited.Urgency);
        Assert.Equal(dueDay, Db.Cases.Single(c => c.Id == id).DueAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Edit_UrgencyOfAStartedWorkOrder_CountsTheDeadlineFromTheStart()
    {
        var id = await WorkOrderInProgressAsync();
        var started = Db.Cases.Single(c => c.Id == id).StartedAt!.Value;

        await Sut.EditAsync(id, await EditOfAsync(id) with { Urgency = CasePriority.High }, default);

        Assert.Equal(started.AddHours(8), Db.Cases.Single(c => c.Id == id).DueAt); // High = 8 h from the start, as before
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Checklist_AllItemsPassed_CanBeReportedDone()
    {
        var id = await WorkOrderInProgressAsync();
        var detail = await Sut.GetAsync(id, default);
        Assert.DoesNotContain(CaseAction.Complete, detail.AllowedActions); // not before every item has a result

        foreach (var task in detail.Tasks)
        {
            await Sut.UpdateTaskAsync(id, task.Id, new UpdateTaskRequest(CaseTaskStatus.Pass, null, null, null, false), default);
        }

        var done = await Sut.CompleteAsync(id, new CompleteWorkRequest(), default); // meeting 07/11: the same "Completed"
        Assert.Equal(CaseStatus.Completed, done.Status);
        Assert.True(done.IsPreventive);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Checklist_FailWithoutPhoto_Throws()
    {
        var id = await WorkOrderInProgressAsync();
        var task = (await Sut.GetAsync(id, default)).Tasks[0];

        var code = await ErrorCodeAsync(() => Sut.UpdateTaskAsync(id, task.Id,
            new UpdateTaskRequest(CaseTaskStatus.Fail, "Filter torn", null, FailAction.FixedOnSite, false), default));

        Assert.Equal("case.photo_required", code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Checklist_DangerousFail_MakesAnEmergencyRepairCaseLinkedToTheItem()
    {
        var id = await WorkOrderInProgressAsync();
        var task = (await Sut.GetAsync(id, default)).Tasks[1];

        var result = await Sut.UpdateTaskAsync(id, task.Id,
            new UpdateTaskRequest(CaseTaskStatus.Fail, "Water leaks onto the socket", [new TaskPhotoRequest(Photo[0], "Socket under the unit")], FailAction.CreateCase, true), default);

        var item = result.Tasks.Single(t => t.Id == task.Id);
        Assert.NotNull(item.RepairCaseId);
        var repair = Db.Cases.Single(c => c.Id == item.RepairCaseId);
        Assert.Equal(CaseStatus.Approved, repair.Status);
        Assert.Equal(CasePriority.Emergency, Db.PriorityLevels.Single(p => p.Id == repair.PriorityLevelId).Code);
        Assert.Equal("Socket under the unit", Assert.Single(item.Photos).Caption); // meeting 07/11: photos with captions
    }

    // ----- checklist templates -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task DeleteChecklist_UsedByAPlan_Throws()
    {
        await ActivePlanAsync();

        Assert.Equal("maintenance.checklist_in_use",
            await ErrorCodeAsync(() => new ChecklistService(Db, new SmartMaint.Api.Modules.Audit.AuditService(Db, Me, Clock)).DeleteAsync(_acChecklist.Id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task SaveChecklist_Edit_ReplacesTheItems()
    {
        var saved = await new ChecklistService(Db, new SmartMaint.Api.Modules.Audit.AuditService(Db, Me, Clock)).SaveAsync(_acChecklist.Id,
            new ChecklistRequest("Split AC monthly service", null, [new ChecklistItemRequest("Only one item")]), default);

        Assert.Equal("Only one item", Assert.Single(saved.Tasks).Name);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SaveChecklist_ItemNameOfThreeCharacters_IsTheMinimum()
    {
        var validator = new ChecklistRequestValidator();

        Assert.False(validator.Validate(new ChecklistRequest("Heater service", null, [new ChecklistItemRequest("Oi")])).IsValid);
        Assert.True(validator.Validate(new ChecklistRequest("Heater service", null, [new ChecklistItemRequest("Oil")])).IsValid);
        var saved = await new ChecklistService(Db, new SmartMaint.Api.Modules.Audit.AuditService(Db, Me, Clock))
            .SaveAsync(null, new ChecklistRequest("Heater service", null, [new ChecklistItemRequest("Oil")]), default);
        Assert.Equal("Oil", Assert.Single(saved.Tasks).Name);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Generator_EveryWorkOrder_SharesOneArchivedPreventiveCategory()
    {
        await ActivePlanAsync(NewPlan(AcInRoomA, AcInRoomA2));

        await Generator.RunOnceAsync(default);
        Clock.Now = Clock.Now.AddMonths(1);
        await Generator.RunOnceAsync(default);

        var workOrders = Db.Cases.Where(c => c.TriggerWorkOrderId != null).ToList();
        Assert.Equal(4, workOrders.Count);
        var category = Db.CaseCategories.Single(c => c.Id == Assert.Single(workOrders.Select(w => w.CategoryId).Distinct()));
        Assert.Equal("Preventive maintenance", category.Name);
        Assert.NotNull(category.ArchivedAt); // nobody can pick it when reporting a problem
    }

    // ----- one asset type per trigger (Review 2, 02/12) -----

    /// <summary>A fan in room 502, of another type than the air conditioners.</summary>
    private Asset Fan()
    {
        var fan = new Asset
        {
            RoomId = RoomA2.Id, Name = "Fan 502",
            Type = new AssetType { CategoryId = Db.AssetCategories.First().Id, Code = "FAN", Name = "Fan" },
        };
        Db.Assets.Add(fan);
        Db.SaveChanges();
        return fan;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task CreatePlan_WithTheAssetType_ShowsItOnTheTrigger()
    {
        As(Staff);
        var request = NewPlan(AcInRoomA, AcInRoomA2);

        var plan = await Plans.CreateAsync(request with { Trigger = request.Trigger with { AssetTypeId = AcInRoomA.TypeId } }, default);

        var trigger = Assert.Single(plan.Triggers);
        Assert.Equal(AcInRoomA.TypeId, trigger.AssetTypeId);
        Assert.Equal("Split AC", trigger.AssetTypeName);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task CreatePlan_WithoutTheAssetType_TakesTheOneItsAssetsShare()
    {
        As(Staff);

        // the web deployed before does not send it
        Assert.Equal(AcInRoomA.TypeId, Assert.Single((await Plans.CreateAsync(NewPlan(AcInRoomA, AcInRoomA2), default)).Triggers).AssetTypeId);
        Assert.Equal("maintenance.wrong_asset_type", await ErrorCodeAsync(() => Plans.CreateAsync(NewPlan(AcInRoomA, Fan()), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task AddTrigger_AnAssetOfAnotherType_Throws()
    {
        As(Staff);
        var plan = await Plans.CreateAsync(NewPlan(AcInRoomA), default);
        var request = NewTrigger(1, FrequencyUnit.Month, AcInRoomA2) with { AssetTypeId = Fan().TypeId };

        Assert.Equal("maintenance.wrong_asset_type", await ErrorCodeAsync(() => Plans.AddTriggerAsync(plan.Id, request, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task UpdateTrigger_AnotherTypeWithItsAssets_ReplacesBothAndGoesBackForApproval()
    {
        var id = await ActivePlanAsync();
        As(Staff);
        var fan = Fan();
        var trigger = Assert.Single((await Plans.GetAsync(id, default)).Triggers);
        var rows = NewTrigger(1, FrequencyUnit.Month, fan).Assets;

        var plan = await Plans.UpdateTriggerAsync(id, trigger.Id, TriggerOf(trigger) with { AssetTypeId = fan.TypeId, Assets = rows }, default);

        Assert.Equal(TriggerStatus.PendingApproval, plan.Status);
        Assert.Equal("Fan", Assert.Single(plan.Triggers).AssetTypeName);
        Assert.Equal(fan.Id, Assert.Single(plan.Triggers[0].Assets).AssetId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void TriggerValidator_AssetTypeZero_IsInvalid_MissingIsFine()
    {
        var request = NewTrigger(1, FrequencyUnit.Month, AcInRoomA);

        Assert.False(new TriggerRequestValidator().Validate(request with { AssetTypeId = 0 }).IsValid);
        Assert.True(new TriggerRequestValidator().Validate(request).IsValid);
    }

    // ----- Leader 09/12: a declined preventive work order tells the staff that the plan row still names the technician -----

    private async Task<long> DueWorkOrderAsync()
    {
        await ActivePlanAsync(); // due in 2 days, lead 3: made when the manager approves
        return Db.Cases.Single(c => c.TriggerWorkOrderId != null).Id;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Decline_PreventiveWorkOrder_TellsTheStaffToChangeThePlanRow()
    {
        var id = await DueWorkOrderAsync();
        As(Technician);

        await Sut.DeclineAsync(id, new ReasonRequest("On leave all next week"), default);

        var note = Assert.Single(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("declined"));
        Assert.Contains("The asset row in plan \"Split AC service\" still names this technician", note.Details);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Decline_ByAReplacementTheRowDoesNotName_HasNoPlanHint()
    {
        var id = await DueWorkOrderAsync();
        As(Technician);
        await Sut.DeclineAsync(id, new ReasonRequest("On leave all next week"), default);
        As(Staff);
        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);
        As(Technician2);

        await Sut.DeclineAsync(id, new ReasonRequest("Fully booked with another job"), default);

        var second = Assert.Single(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("Fully booked"));
        Assert.DoesNotContain("asset row in plan", second.Details); // the row names Technician, not Technician2
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Decline_IncidentCase_HasNoPlanHint()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician);

        await Sut.DeclineAsync(id, new ReasonRequest("Not my specialty, please reassign"), default);

        var note = Assert.Single(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("declined"));
        Assert.EndsWith("Choose someone else with Edit.", note.Details);
    }
}
