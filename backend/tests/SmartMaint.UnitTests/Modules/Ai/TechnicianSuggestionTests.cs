using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Ai;
using SmartMaint.Api.Modules.Ai.Dtos;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Ai;

/// <summary>
/// BM02 SR-28, meeting note 18/11: the AI suggests who should take a case, end to end with a fake AI. Only a suggestion:
/// an id that was not offered, or no AI at all, falls back to the ranked list; every question is kept (BR-16).
/// </summary>
public sealed class TechnicianSuggestionTests : CaseTestBase
{
    private readonly FakeAiGateway _ai = new();

    private AiService Ai => new(Db, _ai, Sut, Me, Clock);

    private Task<TechnicianSuggestionResponse> SuggestAsync(long caseId) =>
        Ai.SuggestTechnicianAsync(new TechnicianSuggestionRequest(caseId), default);

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task SuggestTechnician_AiPicksAnOfferedTechnician_IsTheSuggestionAndTheQuestionIsKept()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        _ai.Reply = $$"""{"technicianId": {{Technician2.Id}}, "reason": "Fewer open jobs."}""";

        var result = await SuggestAsync(id);

        Assert.Equal(new TechnicianSuggestionResponse(Technician2.Id, "Fewer open jobs.", SuggestionSource.Ai), result);
        Assert.Contains($"{Technician.Id} | ", _ai.LastPrompt);
        Assert.Contains($"{Technician2.Id} | ", _ai.LastPrompt);
        var conversation = Assert.Single(Db.AiConversations);
        Assert.Equal(AiService.TechnicianContext, conversation.ContextType);
        Assert.Equal(Staff.Id, conversation.UserId);
        Assert.Equal(_ai.Reply, Assert.Single(Db.AiMessages).Reply);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task SuggestTechnician_AiNamesSomeoneNotOffered_FallsBackToTheRankedList()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        _ai.Reply = """{"technicianId": 99999, "reason": "Made up."}""";

        var result = await SuggestAsync(id);

        Assert.Equal(SuggestionSource.Rules, result.Source);
        Assert.Contains(result.TechnicianId, new long?[] { Technician.Id, Technician2.Id });
        Assert.Single(Db.AiConversations); // the wrong answer is still kept
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SuggestTechnician_OnlyTheCurrentTechnicianIsActive_NobodyAndTheAiIsNotAsked()
    {
        var id = await CaseAtAsync(CaseStatus.Approved); // Technician has it
        Db.Technicians.Single(t => t.Id == Technician2.Id).Status = UserStatus.Deactivated;
        await Db.SaveChangesAsync();
        As(Staff);

        var result = await SuggestAsync(id);

        Assert.Null(result.TechnicianId);
        Assert.Equal(SuggestionSource.Rules, result.Source);
        Assert.Equal(0, _ai.Calls);
        Assert.Empty(Db.AiConversations);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SuggestTechnician_AiOff_RankedListWithoutAsking()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        _ai.IsAvailable = false;

        var result = await SuggestAsync(id);

        Assert.Equal(SuggestionSource.Rules, result.Source);
        Assert.NotNull(result.TechnicianId);
        Assert.Equal(0, _ai.Calls);
    }
}
