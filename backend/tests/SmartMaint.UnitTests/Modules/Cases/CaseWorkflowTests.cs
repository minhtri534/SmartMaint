using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>From approval to rating: approve with a technician, accept, decline, start, hold, resume, complete, close / reopen (Edit), rate.</summary>
public sealed class CaseWorkflowTests : CaseTestBase
{
    // ----- Approve names the technician (meeting 07/11: no "Assigned" status) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_WithATechnician_RecordsWhoGotItInTheApprovedRow()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);

        var result = await Sut.ApproveAsync(id, Approval(), default);

        Assert.Equal(CaseStatus.Approved, result.Status);
        Assert.Equal(Technician.Id, result.Technician?.Id);
        var row = result.History[^1];
        Assert.Equal(CaseStatus.Pending, row.From);
        Assert.Equal(Staff.Id, row.By.Id);
        Assert.Equal("Assigned to tech.", row.Reason);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_IsAuditedWithTheStaffMemberAndBothStatuses()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);

        await Sut.ApproveAsync(id, Approval(), default);

        // 01/12 (decision 20): every role's steps are audited, the customer's report too.
        var step = Assert.Single(Db.AuditLogs, a => a.Operation == SmartMaint.Api.Entities.Core.AuditOperation.Action);
        Assert.Equal(Staff.Id, step.AccountId);
        Assert.Equal(SmartMaint.Api.Entities.Core.AuditTarget.Case, step.TargetType);
        Assert.Contains("\"status\":\"Pending\"", step.OldValue);
        Assert.Contains("\"action\":\"Approve\"", step.NewValue);
        Assert.Contains("\"status\":\"Approved\"", step.NewValue);
        Assert.Contains(Db.AuditLogs, a => a.Operation == SmartMaint.Api.Entities.Core.AuditOperation.Create && a.AccountId == Customer.Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_UserWhoIsNotATechnician_Throws()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);

        Assert.Equal("case.invalid_technician",
            await ErrorCodeAsync(() => Sut.ApproveAsync(id, Approval(technician: Customer), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Reassign_ApprovedCaseNotAcceptedYet_JustChangesTheTechnician()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Staff);

        var result = await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);

        Assert.Equal(CaseStatus.Approved, result.Status);
        Assert.Equal(Technician2.Id, result.Technician?.Id);
        Assert.Null(result.NextCase); // no new case: nobody had taken the work yet
        Assert.Contains(Db.Notifications, n => n.UserId == Technician2.Id && n.Details.Contains("assigned to you"));
    }

    // Leader 09/12: a reassign before anyone took the work keeps the status, so it writes an update row of its own.
    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Reassign_BeforeAccept_TimelineNamesTheNewAndTheOldTechnician()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Staff);
        var rowsBefore = (await Sut.GetAsync(id, default)).History.Count;

        var result = await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);

        Assert.Equal(rowsBefore + 1, result.History.Count);
        var row = Assert.Single(result.History, h => h.Reason == "Reassigned to tech2 (was tech).");
        Assert.Equal(CaseStatus.Approved, row.From);
        Assert.Equal(CaseStatus.Approved, row.To);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Reassign_AfterADecline_TimelineNamesOnlyTheNewTechnician()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician);
        await Sut.DeclineAsync(id, new ReasonRequest("Fully booked with another job"), default);
        As(Staff);

        var result = await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);

        Assert.Contains(result.History, h => h.Reason == "Reassigned to tech2.");
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Reassign_ToTheSameTechnicianBeforeAccept_WritesNoRow()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Staff);
        var rowsBefore = Db.CaseStatusHistory.Count(h => h.CaseId == id);

        Assert.Equal("case.same_technician",
            await ErrorCodeAsync(() => Sut.ReassignAsync(id, new ReassignRequest(Technician.Id), default)));
        Assert.Equal(rowsBefore, Db.CaseStatusHistory.Count(h => h.CaseId == id));
    }

    // ----- Accept / Decline -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Accept_NamedTechnician_AcceptsTheJob()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician);

        var result = await Sut.AcceptAsync(id, default);

        Assert.Equal(CaseStatus.Accepted, result.Status);
        Assert.Equal(Technician.Id, result.History[^1].By.Id);
        Assert.Empty(result.Rejections);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Accept_TechnicianWhoIsNotNamed_IsNotFound()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician2);

        Assert.Equal("case.not_found", await ErrorCodeAsync(() => Sut.AcceptAsync(id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Decline_NamedTechnician_LeavesTheCaseApprovedWithNobodyAndKeepsTheDecline()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician);

        var result = await Sut.DeclineAsync(id, new ReasonRequest("Not my specialty, please reassign"), default);

        Assert.Equal(CaseStatus.Approved, result.Status);
        Assert.Null(result.Technician);
        var rejection = Assert.Single(result.Rejections);
        Assert.Equal(Technician.Id, rejection.Technician.Id);
        Assert.Equal("Not my specialty, please reassign", rejection.Reason);
        Assert.Equal(Clock.Now, rejection.RejectedAt);
        Assert.Empty(result.AllowedActions); // the technician still sees the case, but has nothing to do
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Decline_ThenReassignToSomeoneElse_KeepsTheDeclineAndTheNewTechnician()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician);
        await Sut.DeclineAsync(id, new ReasonRequest("Fully booked with another job"), default);
        As(Staff);

        var result = await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);

        Assert.Equal(Technician.Id, Assert.Single(result.Rejections).Technician.Id);
        Assert.Equal(Technician2.Id, result.Technician?.Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Decline_OfAReopenedCase_IsNotShownToTheCustomer()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        await Sut.ReopenAsync(id, new ReasonRequest("The customer says it is not fixed"), default);
        As(Technician);
        await Sut.DeclineAsync(id, new ReasonRequest("Fully booked with another job"), default);
        As(Customer);

        var result = await Sut.GetAsync(id, default);

        Assert.Empty(result.Rejections); // 03/12: the declines are for the building's people only
        Assert.DoesNotContain(result.History, h => h.Reason == "Fully booked with another job");
        Assert.Equal(CaseStatus.Approved, result.History[^1].To); // the step itself stays
    }
    // ----- Start: the SLA clock -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Start_AcceptedCase_StartsTheSlaClock()
    {
        var id = await CaseAtAsync(CaseStatus.Accepted);
        Clock.Now = new DateTimeOffset(2026, 10, 28, 9, 30, 0, TimeSpan.Zero);
        As(Technician);

        var result = await Sut.StartAsync(id, default);

        Assert.Equal(CaseStatus.InProgress, result.Status);
        Assert.Equal(Clock.Now, result.SlaStartedAt);
        Assert.Equal(Clock.Now.AddHours(24), result.DueAt); // Normal = 24 h
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Start_BeforeAccepting_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.StartAsync(id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Start_UrgencyHigh_UsesItsOwnSlaHours()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(id, Approval(CasePriority.High), default);
        As(Technician);
        await Sut.AcceptAsync(id, default);

        var result = await Sut.StartAsync(id, default);

        Assert.Equal(Clock.Now.AddHours(8), result.DueAt);
    }

    // ----- Hold / Resume: the status dropdown and the work clock (meeting 07/11) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Hold_InProgress_StopsTheClockWithoutAReason()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(2);
        As(Technician);

        var result = await Sut.HoldAsync(id, default);

        Assert.Equal(CaseStatus.OnHold, result.Status);
        Assert.Null(result.Hold); // no reason, no expected day any more
        Assert.Equal(2m, result.WorkedHours);
        Assert.Null(result.ClockStartedAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Resume_AfterAHold_TheClockOnlyCountsTheWork()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);
        Clock.Now = Clock.Now.AddHours(2);
        await Sut.HoldAsync(id, default);
        Clock.Now = Clock.Now.AddHours(5); // waiting: not counted
        await Sut.ResumeAsync(id, default);
        Clock.Now = Clock.Now.AddHours(1);

        var result = await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);

        Assert.Equal(3m, result.WorkedHours);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Hold_CaseNotInProgress_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.Accepted);
        As(Technician);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.HoldAsync(id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Resume_ByTechnician_RunsTheClockAgain()
    {
        var id = await CaseAtAsync(CaseStatus.OnHold);
        As(Technician);

        var result = await Sut.ResumeAsync(id, default);

        Assert.Equal(CaseStatus.InProgress, result.Status);
        Assert.Equal(Clock.Now, result.ClockStartedAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task EditContinue_ByStaff_LetsTheTechnicianContinue()
    {
        var id = await CaseAtAsync(CaseStatus.OnHold);

        var result = await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Continue }, default);

        Assert.Equal(CaseStatus.InProgress, result.Status);
        Assert.Equal(Staff.Id, result.History.Last().By.Id);
        Assert.NotNull(result.ClockStartedAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Resume_CaseNotOnHold_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.ResumeAsync(id, default)));
    }

    // ----- Complete: nothing to fill in (meeting 07/11) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Complete_NothingToFill_StopsTheClockAndKeepsTheHours()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(3);
        As(Technician);

        var result = await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);

        Assert.Equal(CaseStatus.Completed, result.Status); // reported done is not closed (BR-13)
        Assert.Equal(3m, result.WorkedHours);
        Assert.Equal(Clock.Now, result.CompletedAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task LogHours_TypedTotal_ReplacesTheMeasuredTimeAndTheClockGoesOn()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(3);
        As(Technician);
        await Sut.LogHoursAsync(id, new LogHoursRequest(1.25m), default);
        Clock.Now = Clock.Now.AddHours(1);

        var result = await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);

        Assert.Equal(2.25m, result.WorkedHours);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task LogHours_AfterCompletion_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);
        As(Technician);

        Assert.Equal("case.invalid_transition",
            await ErrorCodeAsync(() => Sut.LogHoursAsync(id, new LogHoursRequest(2m), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Complete_Again_AfterAReopen_ReplacesTheLabourLine()
    {
        Technician.HourlyRate = 100_000m;
        var id = await CaseAtAsync(CaseStatus.Completed);
        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Reopen, Reason = "Still drips water onto the desk" }, default);
        As(Technician);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        await Sut.LogHoursAsync(id, new LogHoursRequest(2m), default);

        var result = await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);

        Assert.Equal(200_000m, Assert.Single(result.Costs!, c => c.Name == "Labour").Amount);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Complete_CaseOnHold_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.OnHold);
        As(Technician);

        Assert.Equal("case.invalid_transition",
            await ErrorCodeAsync(() => Sut.CompleteAsync(id, new CompleteWorkRequest(), default)));
    }

    // ----- The technician's costs and task notes (meeting 07/11) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task AddCost_WithReceipt_IsKeptAndTellsTheStaff()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);

        var result = await Sut.AddCostAsync(id, new AddCostRequest("Capacitor 35uF", "Shop on Le Loi", 150_000m, "R-102", Photo[0]), default);

        var cost = Assert.Single(result.Costs!);
        Assert.Equal("R-102", cost.ReceiptCode);
        Assert.NotNull(cost.ReceiptUrl);
        Assert.Contains(Db.Notifications, n => n.UserId == Staff.Id && n.Details.Contains("added a cost"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task UpdateCosts_StaffKeepsALine_ItsReceiptStays()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);
        var added = await Sut.AddCostAsync(id, new AddCostRequest("Capacitor 35uF", null, 150_000m, "R-102", null), default);
        As(Staff);

        var result = await Sut.UpdateCostsAsync(id, new UpdateCostsRequest(
            [new CostLineRequest("Capacitor 35uF", "Checked", 140_000m, added.Costs![0].Id), new CostLineRequest("Taxi", null, 50_000m)]), default);

        Assert.Equal(2, result.Costs!.Count);
        Assert.Equal("R-102", result.Costs[0].ReceiptCode);
        Assert.Equal(140_000m, result.Costs[0].Amount);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task UpdateTask_NoteAndCaptionedPhotoWhileStillToDo_AreKept()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;

        var result = await Sut.UpdateTaskAsync(id, taskId, new UpdateTaskRequest(
            SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Pending, "Drain pipe blocked, cleaning it",
            [new TaskPhotoRequest(Photo[0], "Before cleaning")], null, false), default);

        var task = Assert.Single(result.Tasks);
        Assert.Null(task.DoneBy);
        Assert.Equal("Before cleaning", Assert.Single(task.Photos).Caption);
        Assert.Single(task.Notes);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdateTask_RepairCaseFromAnIncidentTask_IsRefused()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;

        var code = await ErrorCodeAsync(() => Sut.UpdateTaskAsync(id, taskId, new UpdateTaskRequest(
            SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Fail, "Compressor burnt out",
            [new TaskPhotoRequest(Photo[0], null)], FailAction.CreateCase, false), default));

        Assert.Equal("case.repair_case_preventive_only", code);
        Assert.Equal(1, Db.Cases.Count()); // no repair case
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task UpdateTask_FailedIncidentTaskWithoutRepairCase_IsSaved()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;

        var result = await Sut.UpdateTaskAsync(id, taskId, new UpdateTaskRequest(
            SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Fail, "Compressor burnt out",
            [new TaskPhotoRequest(Photo[0], null)], null, false), default);

        Assert.Equal(SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Fail, Assert.Single(result.Tasks).Status);
        Assert.Equal(1, Db.Cases.Count());
    }

    // ----- Leader 09/12: the web form edits a task's result (old note and photos shown, saved ones replace them) -----

    private async Task<(long Id, long TaskId)> TaskWithTwoPhotosAsync()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;
        await Sut.UpdateTaskAsync(id, taskId, new UpdateTaskRequest(
            SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Fail, "Filter torn, replaced",
            [new TaskPhotoRequest(Photo[0], "Before"), new TaskPhotoRequest(Photo[0], "After")], null, false), default);
        return (id, taskId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task UpdateTask_EditAfterReopen_ReplacesTheNoteAndDropsThePhotosNotKept()
    {
        var (id, taskId) = await TaskWithTwoPhotosAsync();
        var before = Assert.Single((await Sut.GetAsync(id, default)).Tasks).Photos;

        var result = await Sut.UpdateTaskAsync(id, taskId, new UpdateTaskRequest(
            SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Pass, "Filter replaced again, airflow normal",
            [new TaskPhotoRequest(Photo[0], "Redone")], null, false, KeepPhotoIds: [before[1].Id]), default);

        var task = Assert.Single(result.Tasks);
        Assert.Equal("Filter replaced again, airflow normal", Assert.Single(task.Notes).Note);
        Assert.Equal(["After", "Redone"], task.Photos.Select(p => p.Caption));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task UpdateTask_EditKeepingEverythingWithoutANote_LeavesNoNote()
    {
        var (id, taskId) = await TaskWithTwoPhotosAsync();
        var before = Assert.Single((await Sut.GetAsync(id, default)).Tasks).Photos;

        var result = await Sut.UpdateTaskAsync(id, taskId, new UpdateTaskRequest(
            SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Pass, null, null, null, false,
            KeepPhotoIds: before.Select(p => p.Id).ToList()), default);

        var task = Assert.Single(result.Tasks);
        Assert.Empty(task.Notes); // the note box was emptied: the old note goes
        Assert.Equal(2, task.Photos.Count);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdateTask_EditFailedTaskDroppingEveryPhoto_NeedsAPhoto()
    {
        var (id, taskId) = await TaskWithTwoPhotosAsync();

        var code = await ErrorCodeAsync(() => Sut.UpdateTaskAsync(id, taskId, new UpdateTaskRequest(
            SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Fail, "Filter torn, replaced", null, null, false,
            KeepPhotoIds: []), default));

        Assert.Equal("case.photo_required", code);
        Assert.Equal(2, Assert.Single((await Sut.GetAsync(id, default)).Tasks).Photos.Count); // nothing was removed
    }

    // ----- Close and reopen: from the staff's Edit (meeting 07/11) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task EditClose_CompletedCase_ClosesAndGivesTheCustomerARating()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);

        var result = await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Close }, default);

        Assert.Equal(CaseStatus.Closed, result.Status);
        As(Customer);
        Assert.Contains(CaseAction.Rate, (await Sut.GetAsync(id, default)).AllowedActions);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Get_CompletedCase_OffersCloseAndReopenInTheEditForm()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);
        As(Staff);

        var result = await Sut.GetAsync(id, default);

        Assert.Equal([EditStatusChange.Close, EditStatusChange.Reopen], result.StatusChanges);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task EditClose_CaseStillInProgress_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var edit = await EditOfAsync(id);

        Assert.Equal("case.status_change_not_allowed",
            await ErrorCodeAsync(() => Sut.EditAsync(id, edit with { StatusChange = EditStatusChange.Close }, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Edit_ByTechnician_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);
        var edit = await EditOfAsync(id);
        As(Technician);

        Assert.Equal("case.invalid_transition",
            await ErrorCodeAsync(() => Sut.EditAsync(id, edit with { StatusChange = EditStatusChange.Close }, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task EditReopen_CompletedCase_GivesItBackToTheSameTechnicianAndResetsTheClock()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);

        var result = await Sut.EditAsync(id, await EditOfAsync(id) with
        {
            StatusChange = EditStatusChange.Reopen,
            Reason = "Still dripping after the repair",
        }, default);

        Assert.Equal(CaseStatus.Reopened, result.Status);
        Assert.Equal("Still dripping after the repair", result.History[^1].Reason);
        Assert.Null(result.DueAt);
        Assert.Null(result.CompletedAt);
        Assert.Equal(Technician.Id, result.Technician?.Id);
        As(Technician);
        Assert.Contains(CaseAction.Accept, (await Sut.GetAsync(id, default)).AllowedActions);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Reopen_ClosedExactlySevenDaysAgo_IsStillAllowed()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        Clock.Now = Clock.Now.AddDays(7);

        var result = await Sut.ReopenAsync(id, new ReasonRequest("The customer says it is not fixed"), default);

        Assert.Equal(CaseStatus.Reopened, result.Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task ClosedCase_IsReadOnlyButForReopen()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        As(Staff);

        var actions = (await Sut.GetAsync(id, default)).AllowedActions;

        Assert.Contains(CaseAction.Reopen, actions);
        Assert.DoesNotContain(CaseAction.Edit, actions);
        Assert.DoesNotContain(CaseAction.UpdateCosts, actions);
        Assert.DoesNotContain(CaseAction.ManageFollowers, actions);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Edit_ClosedMoreThanSevenDaysAgo_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        var edit = await EditOfAsync(id);
        Clock.Now = Clock.Now.AddDays(7).AddSeconds(1);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.EditAsync(id, edit with
        {
            StatusChange = EditStatusChange.Reopen,
            Reason = "The customer says it is not fixed",
        }, default)));
    }

    // ----- Rate -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Rate_ClosedCase_SavesStarsAndComment()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        As(Customer);

        var result = await Sut.RateAsync(id, new RateCaseRequest(4, "  Quick fix  "), default);

        Assert.Equal(new RatingResponse(4, "Quick fix", Clock.Now), result.Rating);
        Assert.DoesNotContain(CaseAction.Rate, result.AllowedActions);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Rate_TwiceOrBeforeClosing_Throws()
    {
        var closed = await CaseAtAsync(CaseStatus.Closed);
        var completed = await CaseAtAsync(CaseStatus.Completed);
        As(Customer);
        await Sut.RateAsync(closed, new RateCaseRequest(5, null), default);
        Assert.Equal(5, Assert.Single(Db.CaseRatings.ToList()).Stars);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.RateAsync(closed, new RateCaseRequest(1, null), default)));
        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.RateAsync(completed, new RateCaseRequest(5, null), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Rate_ByAnotherCustomer_IsNotFound()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        As(Customer2);

        Assert.Equal("case.not_found", await ErrorCodeAsync(() => Sut.RateAsync(id, new RateCaseRequest(5, null), default)));
    }

    // ----- The state machine itself -----

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Transitions_NoAction_LeavesAFinalStatus()
    {
        var finals = new[] { CaseStatus.Closed, CaseStatus.Rejected, CaseStatus.Cancelled };

        // Closed is the only final status that still has exits (reopen within 7 days, rate); Rejected and Cancelled have none.
        Assert.All(new[] { CaseStatus.Rejected, CaseStatus.Cancelled },
            s => Assert.DoesNotContain(CaseTransitions.Rules, r => r.From.Contains(s)));
        Assert.Contains(finals, s => CaseTransitions.Rules.Any(r => r.From.Contains(s)));
    }
}
