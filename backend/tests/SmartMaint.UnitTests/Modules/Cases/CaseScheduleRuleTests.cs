using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>Council 21/12: no planned start in the past, no technician on two jobs at the same time.</summary>
public sealed class CaseScheduleRuleTests : CaseTestBase
{
    private ApproveCaseRequest At(DateTimeOffset start, DateTimeOffset? end = null, Account? technician = null) =>
        new(CasePriority.Normal, (technician ?? Technician).Id, PlannedStartAt: start, PlannedEndAt: end);

    private async Task<long> ApprovedAtAsync(DateTimeOffset start, DateTimeOffset end)
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(id, At(start, end), default);
        return id;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_PlannedStartYesterday_Throws()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);

        Assert.Equal("case.planned_start_past",
            await ErrorCodeAsync(() => Sut.ApproveAsync(id, At(Clock.GetUtcNow().AddDays(-1)), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_PlannedStartTenMinutesAgo_IsAccepted()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);

        var result = await Sut.ApproveAsync(id, At(Clock.GetUtcNow().AddMinutes(-10)), default);

        Assert.Equal(CaseStatus.Approved.ToString(), result.Status.ToString());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_TechnicianAlreadyBookedAtThatTime_Throws()
    {
        var now = Clock.GetUtcNow();
        await ApprovedAtAsync(now.AddHours(2), now.AddHours(4));
        var id = (await NewCaseAsync()).Id;
        As(Staff);

        Assert.Equal("case.technician_busy",
            await ErrorCodeAsync(() => Sut.ApproveAsync(id, At(now.AddHours(3), now.AddHours(5)), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Approve_JobStartingWhenTheOtherEnds_IsAccepted()
    {
        var now = Clock.GetUtcNow();
        await ApprovedAtAsync(now.AddHours(2), now.AddHours(4));
        var id = (await NewCaseAsync()).Id;
        As(Staff);

        var result = await Sut.ApproveAsync(id, At(now.AddHours(4), now.AddHours(5)), default);

        Assert.Equal(CaseStatus.Approved.ToString(), result.Status.ToString());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_SameTimeOtherTechnician_IsAccepted()
    {
        var now = Clock.GetUtcNow();
        await ApprovedAtAsync(now.AddHours(2), now.AddHours(4));
        var id = (await NewCaseAsync()).Id;
        As(Staff);

        var result = await Sut.ApproveAsync(id, At(now.AddHours(2), now.AddHours(4), Technician2), default);

        Assert.Equal(CaseStatus.Approved.ToString(), result.Status.ToString());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Reassign_ToATechnicianBusyAtThatTime_Throws()
    {
        var now = Clock.GetUtcNow();
        var busy = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(busy, At(now.AddHours(2), now.AddHours(4), Technician2), default);
        var id = await ApprovedAtAsync(now.AddHours(3), now.AddHours(4));

        Assert.Equal("case.technician_busy",
            await ErrorCodeAsync(() => Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default)));
    }
}
