using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>
/// Audit 22/12, round 1: what stays true when a case changes hands, urgency or round. The planned time, the missed
/// deadline, the hours of the first technician and the customer's rating.
/// </summary>
public sealed class CaseHandoverRuleTests : CaseTestBase
{
    private Case Stored(long id) => Db.Cases.Single(c => c.Id == id);

    private async Task SetPlannedStartAsync(long id, DateTimeOffset start)
    {
        Stored(id).PlannedStartAt = start;
        await Db.SaveChangesAsync();
    }

    private async Task CloseAsync(long id) =>
        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Close }, default);

    private async Task<long> ReopenedAsync()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        As(Staff);
        await Sut.ReopenAsync(id, new ReasonRequest("Still warm after a day"), default);
        return id;
    }

    private async Task WorkAsync(long id, Api.Entities.Accounts.Account technician, decimal hours)
    {
        As(technician);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        await Sut.LogHoursAsync(id, new LogHoursRequest(hours), default);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
    }

    private decimal LabourOf(long id) =>
        Db.Costs.Where(x => x.CaseId == id && x.Kind == CostKind.Labour).ToList().Sum(x => x.Amount);

    // ----- the planned start is stored with seconds, the form sends minutes -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Edit_StoredStartHasSeconds_StillClosesTheCase()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);
        var stored = Clock.Now.AddHours(-3).AddSeconds(50);
        await SetPlannedStartAsync(id, stored);

        await Sut.EditAsync(id, await EditOfAsync(id) with
        {
            PlannedStartAt = stored.AddSeconds(-50), StatusChange = EditStatusChange.Close,
        }, default);

        Assert.Equal(CaseStatus.Closed, Stored(id).Status);
        Assert.Equal(stored, Stored(id).PlannedStartAt); // not changed, so kept as it was
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Edit_StartMovedToAnotherPastMinute_IsRefused()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);
        var stored = Clock.Now.AddHours(-3).AddSeconds(50);
        await SetPlannedStartAsync(id, stored);
        var edit = await EditOfAsync(id) with { PlannedStartAt = stored.AddMinutes(-1), StatusChange = EditStatusChange.Close };

        Assert.Equal("case.planned_start_past", await ErrorCodeAsync(() => Sut.EditAsync(id, edit, default)));
    }

    // ----- reassign work that was taken -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Reassign_AfterThePlannedStart_KeepsTheWindowInTheNewCase()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var start = Stored(id).PlannedStartAt;
        Clock.Now = Clock.Now.AddHours(1).AddMinutes(20);
        As(Staff);

        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);

        var next = Db.Cases.Single(c => c.PreviousCaseId == id);
        Assert.Equal(Technician2.Id, next.AssignedTechnicianId);
        Assert.Equal(start, next.PlannedStartAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Reassign_TakenWorkToABusyTechnician_IsRefused()
    {
        var start = Clock.Now.AddHours(2);
        var x = (await NewCaseAsync()).Id;
        var y = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(x, new(CasePriority.Normal, Technician.Id, PlannedStartAt: start, PlannedEndAt: start.AddHours(2)), default);
        await Sut.ApproveAsync(y, new(CasePriority.Normal, Technician2.Id, PlannedStartAt: start, PlannedEndAt: start.AddHours(2)), default);
        As(Technician);
        await Sut.AcceptAsync(x, default);
        As(Staff);

        Assert.Equal("case.technician_busy",
            await ErrorCodeAsync(() => Sut.ReassignAsync(x, new ReassignRequest(Technician2.Id), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Reassign_WhenThePlannedTimeIsOver_IsNotAClash()
    {
        var start = Clock.Now.AddHours(2);
        var x = (await NewCaseAsync()).Id;
        var y = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(x, new(CasePriority.Normal, Technician.Id, PlannedStartAt: start, PlannedEndAt: start.AddHours(2)), default);
        await Sut.ApproveAsync(y, new(CasePriority.Normal, Technician2.Id, PlannedStartAt: start, PlannedEndAt: start.AddHours(2)), default);
        As(Technician);
        await Sut.AcceptAsync(x, default);
        Clock.Now = start.AddHours(2);
        As(Staff);

        await Sut.ReassignAsync(x, new ReassignRequest(Technician2.Id), default);

        Assert.Single(Db.Cases.Where(c => c.PreviousCaseId == x));
    }

    // ----- urgency and the deadline -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Edit_UrgencyOfWorkReportedDone_IsRefused()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);
        var edit = await EditOfAsync(id) with { Urgency = CasePriority.Low, StatusChange = EditStatusChange.Close };

        Assert.Equal("case.urgency_locked", await ErrorCodeAsync(() => Sut.EditAsync(id, edit, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Edit_LowerUrgencyInTime_MovesTheDeadlineAndKeepsItInTheHistory()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var due = Stored(id).DueAt!.Value;

        await Sut.EditAsync(id, await EditOfAsync(id) with { Urgency = CasePriority.Low }, default);

        Assert.True(Stored(id).DueAt > due);
        Assert.Single(Db.CaseStatusHistory.Where(h => h.CaseId == id && h.EventType == CaseEventType.DeadlineMoved));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Edit_LowerUrgencyAfterTheDeadline_KeepsTheMissedDeadline()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var due = Stored(id).DueAt!.Value;
        Clock.Now = due.AddMinutes(1);

        await Sut.EditAsync(id, await EditOfAsync(id) with { Urgency = CasePriority.Low }, default);

        Assert.Equal(due, Stored(id).DueAt);
    }

    // ----- hours of two technicians on one case -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Reassign_ReopenedCase_BillsEachTechnicianAtTheirOwnRate()
    {
        Technician.HourlyRate = 100_000;
        Technician2.HourlyRate = 200_000;
        await Db.SaveChangesAsync();
        var id = await CaseAtAsync(CaseStatus.Accepted);
        As(Technician);
        await Sut.StartAsync(id, default);
        await Sut.LogHoursAsync(id, new LogHoursRequest(2), default);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        await CloseAsync(id);
        await Sut.ReopenAsync(id, new ReasonRequest("Still warm after a day"), default);
        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);

        await WorkAsync(id, Technician2, 1);

        Assert.Equal(2 * 100_000 + 1 * 200_000, LabourOf(id));
        Assert.Equal(1, Stored(id).ActualCompletionHours); // the hours of the technician who has the case now
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Reopen_SameTechnician_StillHasOneLabourLine()
    {
        Technician.HourlyRate = 100_000;
        await Db.SaveChangesAsync();
        var id = await ReopenedAsync();

        await WorkAsync(id, Technician, 3);

        Assert.Single(Db.Costs.Where(x => x.CaseId == id && x.Kind == CostKind.Labour));
        Assert.Equal(300_000, LabourOf(id));
    }

    // ----- a missed deadline and a reopen -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Reopen_LateCase_RemembersTheMissedDeadline()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(30); // Normal = 24 h
        As(Technician);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        await CloseAsync(id);

        await Sut.ReopenAsync(id, new ReasonRequest("Still warm after a day"), default);

        Assert.True(Stored(id).MissedDeadlineBefore);
        Assert.Null(Stored(id).DueAt); // the next round gets its own deadline
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Reopen_CaseDoneInTime_HasNoMissedDeadline()
    {
        var id = await ReopenedAsync();

        Assert.False(Stored(id).MissedDeadlineBefore);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Reopen_PreventiveWorkOrder_KeepsTheDueDayOfItsPlan()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        var due = Clock.Now.AddDays(2);
        Stored(id).TriggerWorkOrderId = 999;
        Stored(id).DueAt = due;
        await Db.SaveChangesAsync();
        As(Staff);

        await Sut.ReopenAsync(id, new ReasonRequest("The filter is still dirty"), default);

        Assert.Equal(due, Stored(id).DueAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Reopen_PreventiveWorkOrderAfterItsDueDay_GetsANewDeadline()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        Stored(id).TriggerWorkOrderId = 999;
        Stored(id).DueAt = Clock.Now.AddDays(1);
        await Db.SaveChangesAsync();
        Clock.Now = Clock.Now.AddDays(4);
        As(Staff);

        await Sut.ReopenAsync(id, new ReasonRequest("The filter is still dirty"), default);

        Assert.Null(Stored(id).DueAt); // it can be met and moved again
        Assert.False(Stored(id).MissedDeadlineBefore); // the plan's day was met
    }

    private Task<CaseDetailResponse> EditToReopenAsync(long id, CasePriority urgency)
    {
        var c = Stored(id);
        return Sut.EditAsync(id, new EditCaseRequest(
            urgency, c.CategoryId, c.PlannedStartAt, c.PlannedEndAt, [], c.Title, c.Description,
            EditStatusChange.Reopen, "Still warm after a day"), default);
    }

    [Theory]
    [InlineData(10, CasePriority.High, false)] // in time for Normal (24 h), although High has only 8 h
    [InlineData(30, CasePriority.Emergency, true)]
    [InlineData(30, CasePriority.High, true)]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task EditReopen_WithAnotherUrgency_JudgesTheOldRoundByItsOwnDeadline(int hours, CasePriority urgency, bool missed)
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(hours);
        As(Technician);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        As(Staff);

        await EditToReopenAsync(id, urgency);

        Assert.Equal(missed, Stored(id).MissedDeadlineBefore);
        Assert.Equal(CaseStatus.Reopened, Stored(id).Status);
    }

    // ----- the rating -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Rate_AfterAReopen_ReplacesTheOldRating()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        Clock.Now = Clock.Now.AddMinutes(1);
        As(Customer);
        await Sut.RateAsync(id, new RateCaseRequest(1, "Still warm"), default);
        Clock.Now = Clock.Now.AddHours(1);
        As(Staff);
        await Sut.ReopenAsync(id, new ReasonRequest("Still warm after a day"), default);
        await WorkAsync(id, Technician, 1);
        await CloseAsync(id);
        As(Customer);

        await Sut.RateAsync(id, new RateCaseRequest(5, null), default);

        var rating = Assert.Single(Db.Set<CaseRating>().Where(r => r.CaseId == id));
        Assert.Equal(5, rating.Stars);
        Assert.Null(rating.Comment);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Rate_TwiceInTheSameRound_IsRefused()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        As(Customer);
        await Sut.RateAsync(id, new RateCaseRequest(4, null), default);

        Assert.Equal("case.invalid_transition",
            await ErrorCodeAsync(() => Sut.RateAsync(id, new RateCaseRequest(5, null), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Rate_CaseThatGoesOnWithAnotherTechnician_IsRefused()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Staff);
        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);
        As(Customer);

        Assert.Equal("case.invalid_transition",
            await ErrorCodeAsync(() => Sut.RateAsync(id, new RateCaseRequest(5, null), default)));
    }
}
