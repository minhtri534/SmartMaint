using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Analytics;
using SmartMaint.Api.Modules.Analytics.Dtos;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Analytics;

/// <summary>
/// Audit 22/12, round 1: the manager's figures count one job once, never average a negative time, agree with each other
/// and follow the building filter.
/// </summary>
public sealed class JobCountingTests : CaseTestBase
{
    private AnalyticsService Analytics => new(Db, Me, new BuildingScope(Db, Me), Clock);

    private static readonly AnalyticsQuery All = new();

    private async Task<OverviewResponse> OverviewAsync(AnalyticsQuery? query = null)
    {
        As(Manager);
        return await Analytics.OverviewAsync(query ?? All, default);
    }

    private async Task<long> ReassignedAsync()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);
        await Sut.LogHoursAsync(id, new LogHoursRequest(2), default);
        As(Staff);
        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);
        Clock.Now = Clock.Now.AddMinutes(5);
        return Db.Cases.Single(c => c.PreviousCaseId == id).Id;
    }

    // ----- a job given to another technician -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Overview_ReassignedJobStillOpen_IsReportedOnceAndNotDone()
    {
        await ReassignedAsync();

        var o = await OverviewAsync();

        Assert.Equal((1, 0, 1), (o.Current.Reported, o.Current.Completed, o.Backlog.Open));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Technicians_ReassignedJobDone_CountsForTheLastOneAndKeepsTheHoursOfTheFirst()
    {
        var next = await ReassignedAsync();
        As(Technician2);
        await Sut.AcceptAsync(next, default);
        await Sut.StartAsync(next, default);
        await Sut.LogHoursAsync(next, new LogHoursRequest(1), default);
        await Sut.CompleteAsync(next, new CompleteWorkRequest(), default);
        Clock.Now = Clock.Now.AddMinutes(5);
        As(Manager);

        var rows = (await Analytics.TechniciansAsync(All, default)).ToDictionary(r => r.Technician.Id);

        Assert.Equal((0, 2m), (rows[Technician.Id].Completed, rows[Technician.Id].LaborHours));
        Assert.Equal((1, 1m), (rows[Technician2.Id].Completed, rows[Technician2.Id].LaborHours));
    }

    // ----- first response -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task FirstResponse_CustomerEmergency_IsFromTheReportToTheApproval()
    {
        var id = (await NewCaseAsync()).Id;
        Clock.Now = Clock.Now.AddMinutes(12);
        As(Staff);
        await Sut.ApproveAsync(id, Approval(CasePriority.Emergency), default);
        Clock.Now = Clock.Now.AddMinutes(5);

        var o = await OverviewAsync();

        Assert.Equal(12, o.Current.AvgFirstResponseMinutes);
        Assert.Equal(12, o.Emergency.AvgAcknowledgeMinutes);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task FirstResponse_EmergencyReopenedLater_IsNeverNegative()
    {
        var id = (await NewCaseAsync()).Id;
        Clock.Now = Clock.Now.AddMinutes(12);
        As(Staff);
        await Sut.ApproveAsync(id, Approval(CasePriority.Emergency), default);
        As(Technician);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Close }, default);
        Clock.Now = Clock.Now.AddDays(1);
        await Sut.ReopenAsync(id, new ReasonRequest("Water is back again"), default);
        Clock.Now = Clock.Now.AddMinutes(5);

        var o = await OverviewAsync();

        Assert.Equal(12, o.Current.AvgFirstResponseMinutes);
        Assert.Equal(12, o.Emergency.AvgAcknowledgeMinutes);
    }

    // ----- SLA met after a reopen -----

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SlaMet_LateThenReopenedAndDoneInTime_IsStillMissed()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(30); // Normal = 24 h
        As(Technician);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Close }, default);
        await Sut.ReopenAsync(id, new ReasonRequest("Still warm after a day"), default);
        As(Technician);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        Clock.Now = Clock.Now.AddHours(1);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        Clock.Now = Clock.Now.AddDays(2); // both deadlines are over

        Assert.Equal(0, (await OverviewAsync()).Current.OnTimeRate);
    }

    // ----- the Open tile and the backlog chart -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task BacklogChart_Today_EqualsTheOpenTile()
    {
        await CaseAtAsync(CaseStatus.Completed); // done, the staff still has to check it
        var pm = await CaseAtAsync(CaseStatus.Approved);
        Db.Cases.Single(c => c.Id == pm).TriggerWorkOrderId = 999;
        await Db.SaveChangesAsync();
        await CaseAtAsync(CaseStatus.Closed);
        await ReassignedAsync();

        var open = (await OverviewAsync()).Backlog.Open;
        var chart = await Analytics.ChartAsync(new ChartQuery { Metric = ChartMetric.Backlog, Step = ChartStep.Day }, default);

        Assert.Equal(3, open);
        Assert.Equal(open, chart.Points[^1].Value);
    }

    // ----- came in vs finished -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Weekly_RejectedRequest_ComesInAndGoesOut()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.RejectAsync(id, new RejectCaseRequest(RejectReason.OutOfScope, "This is not our building work"), default);
        Clock.Now = Clock.Now.AddMinutes(5);

        var weekly = (await OverviewAsync()).Weekly;

        Assert.Equal((1, 1), (weekly.Sum(w => w.Reported), weekly.Sum(w => w.Completed)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Weekly_FirstWeek_IsCutToThePeriod()
    {
        await NewCaseAsync(); // Wednesday 28/10
        var thursday = DateOnly.FromDateTime(Clock.Now.DateTime).AddDays(1);
        Clock.Now = Clock.Now.AddDays(2);

        var o = await OverviewAsync(new AnalyticsQuery { From = thursday, To = thursday.AddDays(1) });

        Assert.Equal(0, o.Current.Reported);
        Assert.Equal(0, o.Weekly.Sum(w => w.Reported));
    }

    // ----- needs attention of one building -----

    private async Task<(long CaseId, long BuildingId, long OtherBuildingId)> OverdueCaseAsync()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(30); // Normal = 24 h
        As(Manager);
        var building = Db.Cases.Where(c => c.Id == id).Select(c => c.Room.Floor.BuildingId).Single();
        return (id, building, Db.Buildings.First(b => b.Id != building).Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Attention_OfTheBuilding_HasItsOverdueCase()
    {
        var (id, building, _) = await OverdueCaseAsync();

        Assert.Contains(await Analytics.AttentionAsync(building, default), i => i.CaseId == id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Attention_OfTheManagersOtherBuilding_LeavesTheCaseOut()
    {
        var (id, _, other) = await OverdueCaseAsync();
        Db.ManagerBuildingAssignments.Add(new() { ManagerId = Manager.Id, BuildingId = other });
        await Db.SaveChangesAsync();

        Assert.DoesNotContain(await Analytics.AttentionAsync(other, default), i => i.CaseId == id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Attention_OfABuildingThatIsNotYours_IsRefused()
    {
        await OverdueCaseAsync();

        Assert.Equal("analytics.building_not_allowed", await ErrorCodeAsync(() => Analytics.AttentionAsync(987654, default)));
    }
}
