using ClosedXML.Excel;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Analytics;
using SmartMaint.Api.Modules.Analytics.Dtos;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Analytics;

/// <summary>
/// Council 21/12, comment 8: the manager KPIs (backlog and its age, SLA met, first-time fix, planned work, cost, MTBF,
/// SLA met / backlog charts). Normal data, no data (empty, never NaN) and the edges.
/// </summary>
public sealed class ManagerKpiTests : CaseTestBase
{
    private AnalyticsService Analytics => new(Db, Me, new BuildingScope(Db, Me), Clock);

    private static readonly AnalyticsQuery All = new();

    /// <summary>A normal case in room 501 reported done <paramref name="hoursAfterStart"/> after the start of work.</summary>
    private async Task<long> CompletedAsync(double hoursAfterStart = 2)
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(hoursAfterStart);
        As(Technician);
        await Sut.LogHoursAsync(id, new LogHoursRequest(1), default);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        return id;
    }

    private void Reopened(long caseId) =>
        Db.CaseStatusHistory.Add(new CaseStatusHistory
        {
            CaseId = caseId, NewStatus = CaseStatus.Reopened, ChangedAt = Clock.Now, ChangedById = Staff.Id,
        });

    private void OnlyCost(long caseId, decimal amount)
    {
        Db.Costs.RemoveRange(Db.Costs.Where(x => x.CaseId == caseId));
        if (amount > 0)
        {
            Db.Costs.Add(new Cost { CaseId = caseId, Kind = CostKind.Other, Name = "Part", Amount = amount });
        }
    }

    // ----- no data -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Overview_NoCases_RatesAreEmptyNotNaN()
    {
        As(Manager);

        var o = await Analytics.OverviewAsync(All, default);

        Assert.Equal(new BacklogStats(0, 0, 0), o.Backlog);
        Assert.Equal(new WorkMix(0, 0, 0), o.Mix);
        Assert.Null(o.Current.FirstTimeFixRate);
        Assert.Null(o.Current.OnTimeRate);
        Assert.Null(o.Preventive.OnTimeRate);
        Assert.Null(o.PlannedRate);
        Assert.Equal(0, o.CostTotal);
        Assert.Null(o.CostPerWorkOrder);
    }

    // ----- SLA met -----

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SlaMet_DoneExactlyAtTheDeadline_IsMet()
    {
        var atDeadline = await CompletedAsync();
        var oneMinuteLate = await CompletedAsync();
        foreach (var (id, late) in new[] { (atDeadline, 0), (oneMinuteLate, 1) })
        {
            var c = Db.Cases.Single(x => x.Id == id);
            c.CompletedAt = c.DueAt!.Value.AddMinutes(late);
        }

        await Db.SaveChangesAsync();
        Clock.Now = Clock.Now.AddDays(2);
        As(Manager);

        Assert.Equal(0.5, (await Analytics.OverviewAsync(All, default)).Current.OnTimeRate);
    }

    // ----- first-time fix -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task FirstTimeFix_ReopenedOrNotFixed_AreNotFixedTheFirstTime()
    {
        await CompletedAsync();
        await CompletedAsync();
        var reopened = await CompletedAsync();
        var notFixed = await CompletedAsync();
        Reopened(reopened);
        Db.CaseNotFixedReports.Add(new CaseNotFixedReport { CaseId = notFixed, Reason = "Still warm", ReportedAt = Clock.Now });
        await Db.SaveChangesAsync();
        As(Manager);

        var o = await Analytics.OverviewAsync(All, default);

        Assert.Equal(0.5, o.Current.FirstTimeFixRate);
        Assert.Equal(0.5, Assert.Single(await Analytics.TechniciansAsync(All, default)).FirstTimeFixRate);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task FirstTimeFix_NotFixedReportDeclined_StillCountsAsFixed()
    {
        var id = await CompletedAsync();
        Db.CaseNotFixedReports.Add(new CaseNotFixedReport
        {
            CaseId = id, Reason = "Still warm", ReportedAt = Clock.Now, Answer = NotFixedAnswer.Declined, AnsweredAt = Clock.Now,
        });
        await Db.SaveChangesAsync();
        As(Manager);

        Assert.Equal(1.0, (await Analytics.OverviewAsync(All, default)).Current.FirstTimeFixRate);
    }

    // ----- planned work and cost -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Mix_PreventiveIncidentEmergency_PlannedIsTheShareOfPreventive()
    {
        var preventive = await CompletedAsync();
        await CompletedAsync();
        var emergency = await CompletedAsync();
        var pm = Db.Cases.Single(c => c.Id == preventive);
        pm.TriggerWorkOrderId = 999;
        Db.Cases.Single(c => c.Id == emergency).EmergencyAt = Clock.Now.AddHours(-1);
        OnlyCost(preventive, 300_000);
        OnlyCost(emergency, 600_000);
        await Db.SaveChangesAsync();
        As(Manager);

        var o = await Analytics.OverviewAsync(All, default);

        Assert.Equal(new WorkMix(1, 1, 1), o.Mix);
        Assert.Equal(0.333, o.PlannedRate);
        Assert.Equal(900_000 + Db.Costs.Where(c => c.CaseId != preventive && c.CaseId != emergency).Sum(c => c.Amount), o.CostTotal);
        Assert.Equal(Math.Round(o.CostTotal!.Value / 3, 0), o.CostPerWorkOrder);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Cost_Staff_SeeNoCost()
    {
        var id = await CompletedAsync();
        OnlyCost(id, 200_000);
        await Db.SaveChangesAsync();
        As(Staff);

        var o = await Analytics.OverviewAsync(All, default);

        Assert.Null(o.CostTotal);
        Assert.Null(o.CostPerWorkOrder);
        Assert.Equal(new WorkMix(0, 1, 0), o.Mix);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Mix_DuplicateMergedIntoAnother_IsNotCounted()
    {
        var kept = await CompletedAsync();
        var duplicate = await CompletedAsync();
        Db.Cases.Single(c => c.Id == duplicate).MergedIntoCaseId = kept;
        await Db.SaveChangesAsync();
        As(Manager);

        Assert.Equal(new WorkMix(0, 1, 0), (await Analytics.OverviewAsync(All, default)).Mix);
    }

    // ----- backlog -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Backlog_OpenLateAndDone_AreCountedNow()
    {
        await NewCaseAsync();                          // open, no deadline yet
        await CaseAtAsync(CaseStatus.InProgress);       // due in 24 h
        await CaseAtAsync(CaseStatus.Closed);           // finished
        Clock.Now = Clock.Now.AddHours(25);
        As(Manager);

        var backlog = (await Analytics.OverviewAsync(All, default)).Backlog;

        Assert.Equal(2, backlog.Open);
        Assert.Equal(1, backlog.Late);
        Assert.Equal(0, backlog.Aged);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Backlog_OpenForExactlySevenDays_IsAgedOnlyAfter()
    {
        await NewCaseAsync();
        As(Manager);

        Clock.Now = Clock.Now.AddDays(7);
        Assert.Equal(0, (await Analytics.OverviewAsync(All, default)).Backlog.Aged);

        Clock.Now = Clock.Now.AddMinutes(1);
        Assert.Equal(1, (await Analytics.OverviewAsync(All, default)).Backlog.Aged);
    }

    // ----- MTBF -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void Mtbf_ThreeFailures_AveragesTheGaps()
    {
        var first = new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero);

        Assert.Equal(15, AnalyticsService.MtbfDays([first.AddDays(30), first, first.AddDays(10)]));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Mtbf_OneFailure_IsEmpty()
    {
        Assert.Null(AnalyticsService.MtbfDays([DateTimeOffset.UnixEpoch]));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Mtbf_NoFailure_IsEmpty()
    {
        Assert.Null(AnalyticsService.MtbfDays([]));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Failures_ProblemAsset_HasItsMtbf()
    {
        await NewCaseAsync();
        Clock.Now = Clock.Now.AddDays(4);
        await NewCaseAsync();
        As(Manager);

        var asset = Assert.Single((await Analytics.FailuresAsync(All, default)).ProblemAssets);

        Assert.Equal(AcInRoomA.Id, asset.Id);
        Assert.Equal(2, asset.Repairs);
        Assert.Equal(4, asset.MtbfDays);
    }

    // ----- charts -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Chart_SlaMet_IsTheOnTimeRateByBuilding()
    {
        await CompletedAsync(2);
        await CompletedAsync(30);
        As(Manager);

        var chart = await Analytics.ChartAsync(new ChartQuery { Metric = ChartMetric.SlaMet }, default);

        Assert.Equal("%", chart.Unit);
        Assert.Equal(50, Assert.Single(chart.Breakdown).Value);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Chart_Backlog_CountsWhatIsOpenAtTheEndOfEachDay()
    {
        var today = DateOnly.FromDateTime(Clock.Now.ToOffset(TimeSpan.FromHours(7)).DateTime);
        await NewCaseAsync();                    // today, still open
        As(Manager);

        var chart = await Analytics.ChartAsync(new ChartQuery
        {
            From = today.AddDays(-1), To = today, Metric = ChartMetric.Backlog, Step = ChartStep.Day,
        }, default);

        Assert.Equal([0d, 1d], chart.Points.Select(p => p.Value ?? -1));
        Assert.Equal(1, Assert.Single(chart.Breakdown).Value);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Chart_Backlog_FinishedCaseIsNotOpen()
    {
        await CaseAtAsync(CaseStatus.Closed);
        As(Manager);

        var chart = await Analytics.ChartAsync(new ChartQuery { Metric = ChartMetric.Backlog, Step = ChartStep.Day }, default);

        Assert.Equal(0, chart.Points[^1].Value);
        Assert.Empty(chart.Breakdown);
    }

    // ----- export -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Export_Overview_HasTheKpisAndTheWorkMix()
    {
        await CompletedAsync();
        As(Manager);

        var (_, content) = await Analytics.ExportAsync(new ExportQuery { Tab = ExportTab.Overview }, default);
        using var book = new XLWorkbook(new MemoryStream(content));

        Assert.Equal(["Overview", "By building", "Work mix", "Cases"], book.Worksheets.Select(w => w.Name));
        var figures = book.Worksheet("Overview").Column(1).CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains("First-time fix (%)", figures);
        Assert.Contains("PM on time (%)", figures);
        Assert.Contains("Planned work (%)", figures);
    }
}
