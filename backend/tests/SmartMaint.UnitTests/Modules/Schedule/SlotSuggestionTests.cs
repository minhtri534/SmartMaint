using SmartMaint.Api.Modules.Schedule.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Schedule;

/// <summary>
/// Council 21/12 (comment 7): POST api/schedule/suggestions. Matching specialty first, then the earliest free slot in
/// working hours (08:00-17:00, Mon-Sat), then the fewest booked hours that week. Only a suggestion.
/// </summary>
public sealed class SlotSuggestionTests : ScheduleTestBase
{
    private async Task<SlotSuggestionsResponse> SuggestAsync(SlotSuggestionRequest request)
    {
        As(Staff);
        return await Schedule.SuggestAsync(request, default);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Suggest_AcCase_HvacTechnicianFirstEvenWhenBusierThisMorning()
    {
        await BookAsync(Technician, Local(0, 8), Local(0, 10));
        var id = (await NewCaseAsync()).Id;

        var result = await SuggestAsync(new SlotSuggestionRequest(CaseId: id));

        Assert.Equal(2m, result.DurationHours);
        Assert.Equal("HVAC", result.Specialty);
        Assert.Equal(2, result.Suggestions.Count);
        var best = result.Suggestions[0];
        Assert.Equal(Technician.Id, best.TechnicianId);
        Assert.True(best.Fits);
        Assert.Equal(Local(0, 10), best.Start);
        Assert.Equal(Local(0, 12), best.End);
        Assert.Equal("HVAC · Free today 10:00 · 2 h this week", best.Reason);
        Assert.Equal(Technician2.Id, result.Suggestions[1].TechnicianId);
        Assert.Equal(Local(0, 8), result.Suggestions[1].Start);
        Assert.StartsWith("Other trade", result.Suggestions[1].Reason);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Suggest_OneTechnicianOnSaturday_NextFreeSlotsSkipSunday()
    {
        Clock.Now = Local(2, 8); // Saturday 31/10
        var result = await SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA, TechnicianId: Technician.Id, DurationHours: 1));

        Assert.Equal([Local(2, 8), Local(4, 8), Local(5, 8)], result.Suggestions.Select(s => s.Start));
        Assert.All(result.Suggestions, s => Assert.Equal(Technician.Id, s.TechnicianId));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Suggest_SameTime_FewerBookedHoursThatWeekFirst()
    {
        await BookAsync(Technician, Local(1, 8), Local(1, 11));

        var result = await SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA));

        Assert.Null(result.Specialty);
        Assert.Equal([Technician2.Id, Technician.Id], result.Suggestions.Select(s => s.TechnicianId));
        Assert.Equal(0m, result.Suggestions[0].WeekHours);
        Assert.Equal(3m, result.Suggestions[1].WeekHours);
        Assert.Equal("Free today 08:00 · Free week", result.Suggestions[0].Reason);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Suggest_ForTheCaseBeingPlanned_ItsOwnWindowIsNotBusy()
    {
        var id = await BookAsync(Technician, Local(0, 8), Local(0, 10));

        var result = await SuggestAsync(new SlotSuggestionRequest(CaseId: id, TechnicianId: Technician.Id));

        Assert.Equal(Local(0, 8), result.Suggestions[0].Start);
        Assert.Equal(Local(0, 10), result.Suggestions[0].End); // the case's planned length
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Suggest_SpecialtyNobodyHas_NoSuggestion()
    {
        var result = await SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA, SpecialtyId: Elevator.Id));

        Assert.Equal("Elevator", result.Specialty);
        Assert.Empty(result.Suggestions);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Suggest_LongerThanAWorkingDay_Throws()
    {
        Assert.Equal("schedule.duration_outside_hours",
            await ErrorCodeAsync(() => SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA, DurationHours: 9.5m))));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Suggest_CaseOfAnotherBuilding_NotFound()
    {
        var id = (await NewCaseAsync(room: RoomB)).Id;

        Assert.Equal("schedule.case_not_found", await ErrorCodeAsync(() => SuggestAsync(new SlotSuggestionRequest(CaseId: id))));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Suggest_NoCaseNorBuilding_Throws()
    {
        Assert.Equal("schedule.place_required", await ErrorCodeAsync(() => SuggestAsync(new SlotSuggestionRequest())));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Suggest_UnknownSpecialty_NotFound()
    {
        Assert.Equal("schedule.specialty_not_found",
            await ErrorCodeAsync(() => SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA, SpecialtyId: 999))));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Suggest_SlotEndingExactlyAtFive_IsOffered()
    {
        await BookAsync(Technician, Local(0, 8), Local(0, 15));

        var result = await SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA, TechnicianId: Technician.Id));

        Assert.Equal(Local(0, 15), result.Suggestions[0].Start);
        Assert.Equal(Local(0, 17), result.Suggestions[0].End);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Suggest_HalfAnHourShortToday_GoesToTomorrowMorning()
    {
        await BookAsync(Technician, Local(0, 8), Local(0, 15, 30));

        var result = await SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA, TechnicianId: Technician.Id));

        Assert.Equal(Local(1, 8), result.Suggestions[0].Start);
        Assert.Equal("Free tomorrow 08:00 · 7.5 h this week", result.Suggestions[0].Reason);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Suggest_AskedAfterHours_FirstSlotNextWorkingMorning()
    {
        Clock.Now = Local(0, 16, 40); // the next half hour, 17:00, is the end of the day

        var result = await SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA, DurationHours: 0.5m));

        Assert.All(result.Suggestions, s => Assert.Equal(Local(1, 8), s.Start));
        Assert.Equal(Local(1, 8, 30), result.Suggestions[0].End);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Suggest_WholeWorkingDay_IsAccepted()
    {
        var result = await SuggestAsync(new SlotSuggestionRequest(BuildingId: BuildingA, DurationHours: 9));

        Assert.Equal(Local(0, 8), result.Suggestions[0].Start);
        Assert.Equal(Local(0, 17), result.Suggestions[0].End);
    }
}
