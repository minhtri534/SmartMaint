using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Schedule;
using SmartMaint.Api.Modules.Schedule.Dtos;
using SmartMaint.Api.Modules.Schedule.Validators;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Schedule;

/// <summary>Council 21/12 (comment 7): GET api/schedule, the technicians' week, and how a job is placed on it.</summary>
public sealed class ScheduleWeekTests : ScheduleTestBase
{
    private static readonly DateOnly Monday = new(2026, 10, 26);

    private static ScheduleQuery Week(long? technicianId = null) =>
        new() { From = Monday, To = Monday.AddDays(6), TechnicianId = technicianId };

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Week_Staff_EveryTechnicianWithTheirBlocks()
    {
        var id = await BookAsync(Technician, Local(0, 9), Local(0, 11));
        As(Staff);

        var result = await Schedule.GetAsync(Week(), default);

        Assert.Equal([Technician.Id, Technician2.Id], result.Technicians.Select(t => t.Id));
        var row = result.Technicians[0];
        Assert.Equal(["HVAC"], row.Specialties);
        Assert.Equal(2m, row.BookedHours);
        var block = Assert.Single(row.Blocks);
        Assert.Equal(id, block.CaseId);
        Assert.Equal(ScheduleBlockKind.Repair, block.Kind);
        Assert.Equal(CaseStatus.Approved, block.Status);
        Assert.Equal(Local(0, 9), block.Start);
        Assert.True(block.Timed);
        Assert.True(block.Mine);
        Assert.NotNull(block.Title);
        Assert.Empty(result.Technicians[1].Blocks);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Week_CaseOfAnotherBuilding_BusyWithoutTitle()
    {
        await BookAsync(Technician, Local(0, 9), Local(0, 11), RoomB);
        As(Staff);

        var block = Assert.Single((await Schedule.GetAsync(Week(), default)).Technicians[0].Blocks);

        Assert.False(block.Mine);
        Assert.Null(block.Title);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Week_Technician_OnlyHisOwnRow()
    {
        await BookAsync(Technician, Local(0, 9), Local(0, 11), RoomB);
        As(Technician);

        var result = await Schedule.GetAsync(Week(), default);

        var row = Assert.Single(result.Technicians);
        Assert.Equal(Technician.Id, row.Id);
        Assert.NotNull(Assert.Single(row.Blocks).Title);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Week_TechnicianAsksForAnother_Forbidden()
    {
        As(Technician);

        Assert.Equal("schedule.own_only", await ErrorCodeAsync(() => Schedule.GetAsync(Week(Technician2.Id), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Week_EndBeforeStart_Throws()
    {
        As(Staff);

        Assert.Equal("schedule.invalid_range",
            await ErrorCodeAsync(() => Schedule.GetAsync(new ScheduleQuery { From = Monday, To = Monday.AddDays(-1) }, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Week_UnknownTechnician_NotFound()
    {
        As(Manager);

        Assert.Equal("schedule.technician_not_found", await ErrorCodeAsync(() => Schedule.GetAsync(Week(99999), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Week_SixWeeksIsTheLongestRange()
    {
        As(Manager);

        var longest = await Schedule.GetAsync(new ScheduleQuery { From = Monday, To = Monday.AddDays(41) }, default);

        Assert.Equal(2, longest.Technicians.Count);
        Assert.Equal("schedule.invalid_range",
            await ErrorCodeAsync(() => Schedule.GetAsync(new ScheduleQuery { From = Monday, To = Monday.AddDays(42) }, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Week_JobEndingAtMidnightBeforeTheWeek_IsNotShown()
    {
        await BookAsync(Technician, Local(0, 9), Local(0, 11));
        As(Staff);

        var nextWeek = await Schedule.GetAsync(new ScheduleQuery { From = Monday.AddDays(7), To = Monday.AddDays(13) }, default);

        Assert.All(nextWeek.Technicians, t => Assert.Empty(t.Blocks));
        Assert.All(nextWeek.Technicians, t => Assert.Equal(0m, t.BookedHours));
    }

    // ----- how a job is placed -------------------------------------------------------------------------------------

    private static ScheduleRules.Job Job(
        bool preventive = false, DateTimeOffset? planned = null, DateTimeOffset? emergencyAt = null, DateTimeOffset? dueAt = null,
        decimal? estimated = null) =>
        new(1, 1, "Job", CaseStatus.Approved, preventive, planned, null, null, emergencyAt, null, dueAt, Local(-1, 8), estimated, 1);

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void Place_PreventiveWithoutTime_OnItsDueDayWithItsEstimatedHours()
    {
        var placed = ScheduleRules.Place(Job(preventive: true, dueAt: Local(2, 23, 59), estimated: 3))!;

        Assert.False(placed.Timed);
        Assert.Equal(ScheduleBlockKind.Preventive, placed.Job.Kind);
        Assert.Equal(Local(2, 8), placed.Start);
        Assert.Equal(Local(2, 11), placed.End);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void Place_EmergencyWithoutWindow_HoldsTwoHoursFromTheAlarm()
    {
        var placed = ScheduleRules.Place(Job(emergencyAt: Local(0, 13)))!;

        Assert.True(placed.Timed);
        Assert.Equal(ScheduleBlockKind.Emergency, placed.Job.Kind);
        Assert.Equal(Local(0, 15), placed.End);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Place_PlannedStartWithoutEnd_OneHourLikeTheDoubleBookingCheck()
    {
        var placed = ScheduleRules.Place(Job(planned: Local(0, 9)))!;

        Assert.Equal(Local(0, 10), placed.End);
        Assert.Null(ScheduleRules.Place(Job()));
    }

    // ----- validators -------------------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Validators_BadInput_Rejected()
    {
        Assert.False(new ScheduleQueryValidator().Validate(new ScheduleQuery { From = Monday, To = Monday.AddDays(42) }).IsValid);
        Assert.False(new SlotSuggestionRequestValidator().Validate(new SlotSuggestionRequest()).IsValid);
        Assert.False(new SlotSuggestionRequestValidator().Validate(new SlotSuggestionRequest(BuildingId: 1, DurationHours: 0.25m)).IsValid);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Validators_EdgeValues_Accepted()
    {
        Assert.True(new ScheduleQueryValidator().Validate(new ScheduleQuery { From = Monday, To = Monday.AddDays(41) }).IsValid);
        Assert.True(new SlotSuggestionRequestValidator().Validate(new SlotSuggestionRequest(BuildingId: 1, DurationHours: 9)).IsValid);
        Assert.True(new SlotSuggestionRequestValidator().Validate(new SlotSuggestionRequest(CaseId: 1, DurationHours: 0.5m)).IsValid);
    }
}
