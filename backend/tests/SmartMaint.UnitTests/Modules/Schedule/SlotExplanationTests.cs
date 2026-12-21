using SmartMaint.Api.Modules.Ai;
using SmartMaint.Api.Modules.Ai.Dtos;
using SmartMaint.Api.Modules.Schedule.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Schedule;

/// <summary>
/// Council 21/12 (comment 7, "algorithm + AI explains"): POST api/ai/slot-explanation. The AI writes one sentence on the
/// first suggestion; it never picks, and every question is kept (BR-16).
/// </summary>
public sealed class SlotExplanationTests : ScheduleTestBase
{
    private readonly FakeAiGateway _ai = new();

    private async Task<SlotExplanationResponse> ExplainAsync(SlotSuggestionRequest request)
    {
        As(Staff);
        return await new AiService(Db, _ai, Sut, Me, Clock).ExplainSlotAsync(request, default);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Explain_AiAnswers_OneSentenceForTheFirstSuggestionAndTheQuestionIsKept()
    {
        var id = (await NewCaseAsync()).Id;
        _ai.Reply = "\"An HVAC technician who is free this morning and has a light week.\"\nExtra line.";

        var result = await ExplainAsync(new SlotSuggestionRequest(CaseId: id));

        Assert.True(result.Available);
        Assert.Equal(Technician.Id, result.TechnicianId);
        Assert.Equal(Local(0, 8), result.Start);
        Assert.Equal("An HVAC technician who is free this morning and has a light week.", result.Sentence);
        Assert.Contains("trade needed: HVAC", _ai.LastPrompt);
        Assert.DoesNotContain(Technician.FullName, _ai.LastPrompt);
        var conversation = Assert.Single(Db.AiConversations);
        Assert.Equal(AiService.TechnicianContext, conversation.ContextType);
        Assert.Equal(Staff.Id, conversation.UserId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Explain_AiOff_NoSentenceAndNothingAsked()
    {
        _ai.IsAvailable = false;

        var result = await ExplainAsync(new SlotSuggestionRequest(BuildingId: BuildingA));

        Assert.False(result.Available);
        Assert.NotNull(result.TechnicianId);
        Assert.Equal(0, _ai.Calls);
        Assert.Empty(Db.AiConversations);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Explain_AiAnswersJson_NoSentenceButTheQuestionIsKept()
    {
        _ai.Reply = """{"technicianId": 1}""";

        var result = await ExplainAsync(new SlotSuggestionRequest(BuildingId: BuildingA));

        Assert.False(result.Available);
        Assert.Null(result.Sentence);
        Assert.Single(Db.AiConversations);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Explain_CaseOfAnotherBuilding_NotFound()
    {
        var id = (await NewCaseAsync(room: RoomB)).Id;

        Assert.Equal("schedule.case_not_found", await ErrorCodeAsync(() => ExplainAsync(new SlotSuggestionRequest(CaseId: id))));
        Assert.Equal(0, _ai.Calls);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Explain_NobodyToSuggest_AiNotAsked()
    {
        var result = await ExplainAsync(new SlotSuggestionRequest(BuildingId: BuildingA, SpecialtyId: Elevator.Id));

        Assert.Equal(SlotExplanationResponse.Unavailable, result);
        Assert.Equal(0, _ai.Calls);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void CleanSentence_TooLong_CutAtTheLimit()
    {
        var sentence = AiService.CleanSentence(new string('a', 400))!;

        Assert.Equal(AiService.MaxSlotSentenceLength + 1, sentence.Length);
        Assert.EndsWith("…", sentence);
        Assert.Null(AiService.CleanSentence("  \n "));
    }
}
