using System.Text.Json;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Ai;
using SmartMaint.Api.Modules.Ai.Dtos;
using SmartMaint.Api.Modules.Ai.Validators;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Ai;

/// <summary>
/// The Administrator's AI activity screen (Leader 29/09): metadata only — who asked, when, role, feature, answered —
/// never the question or the answer.
/// </summary>
public sealed class AiActivityServiceTests : CaseTestBase
{
    private const string SecretQuestion = "Is my neighbour in 502 late with the rent?";
    private const string SecretAnswer = "I cannot share other tenants' information.";
    private readonly AiActivityService _sut;

    public AiActivityServiceTests()
    {
        _sut = new AiActivityService(Db);
    }

    private void Asked(Account who, string context, DateTimeOffset at, bool answered = true, string question = SecretQuestion)
    {
        Db.AiConversations.Add(new AiConversation
        {
            ContextType = context,
            UserId = who.Id,
            Messages = { new AiMessage { Message = question, Reply = answered ? SecretAnswer : null, SentAt = at } },
        });
        Db.SaveChanges();
    }

    private DateTimeOffset Day(int day, int hour = 9) => new(2026, 11, day, hour, 0, 0, TimeSpan.Zero);

    // ----- List -----------------------------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task List_ShowsWhoWhenRoleFeatureAndAnswered_NewestFirst()
    {
        Asked(Customer, AiService.ChatContext, Day(10));
        Asked(Staff, AiService.TechnicianContext, Day(12), answered: false);

        var page = await _sut.ListAsync(new AiActivityQuery(), default);

        Assert.Equal(2, page.TotalCount);
        var first = page.Items[0];
        Assert.Equal((Staff.Id, Staff.FullName, UserRole.Staff, AiFeature.TechnicianSuggestion, false),
            (first.UserId, first.UserName, first.Role, first.Feature, first.Answered));
        Assert.Equal((UserRole.Customer, AiFeature.Chat, true), (page.Items[1].Role, page.Items[1].Feature, page.Items[1].Answered));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task List_NeverReturnsTheQuestionOrTheAnswer()
    {
        Asked(Customer, AiService.ChatContext, Day(10));

        var page = await _sut.ListAsync(new AiActivityQuery(), default);
        var json = JsonSerializer.Serialize(page);

        Assert.DoesNotContain("502", json);
        Assert.DoesNotContain(SecretAnswer, json);
        Assert.DoesNotContain(typeof(AiActivityResponse).GetProperties(), p => p.Name is "Message" or "Reply" or "Question" or "Answer");
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task List_FiltersThatMatchNothing_EmptyPage()
    {
        Asked(Customer, AiService.ChatContext, Day(10));

        var page = await _sut.ListAsync(new AiActivityQuery { Role = UserRole.Technician, Feature = AiFeature.CaseRequest }, default);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task List_ToDay_IncludesItsLastMinute_NotTheNextDay()
    {
        Asked(Customer, AiService.ChatContext, new DateTimeOffset(2026, 11, 20, 23, 59, 0, TimeSpan.Zero));
        Asked(Customer, AiService.ChatContext, new DateTimeOffset(2026, 11, 21, 0, 0, 0, TimeSpan.Zero));
        Asked(Customer, AiService.ChatContext, new DateTimeOffset(2026, 11, 19, 23, 59, 0, TimeSpan.Zero));

        var page = await _sut.ListAsync(
            new AiActivityQuery { From = new DateOnly(2026, 11, 20), To = new DateOnly(2026, 11, 20) }, default);

        var only = Assert.Single(page.Items);
        Assert.Equal(new DateTimeOffset(2026, 11, 20, 23, 59, 0, TimeSpan.Zero), only.SentAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task List_AnsweredFilter_SplitsAnsweredFromUnanswered()
    {
        Asked(Customer, AiService.RequestContext, Day(10));
        Asked(Customer, AiService.RequestContext, Day(11), answered: false);

        var failed = await _sut.ListAsync(new AiActivityQuery { Answered = false }, default);
        var ok = await _sut.ListAsync(new AiActivityQuery { Answered = true }, default);

        Assert.False(Assert.Single(failed.Items).Answered);
        Assert.True(Assert.Single(ok.Items).Answered);
    }

    // ----- Summary --------------------------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Summary_CountsByRoleAndFeature()
    {
        Asked(Customer, AiService.ChatContext, Day(10));
        Asked(Customer, AiService.RequestContext, Day(10), answered: false);
        Asked(Technician, AiService.ChatContext, Day(11));
        Asked(Staff, AiService.TechnicianContext, Day(12));

        var s = await _sut.SummaryAsync(new AiActivityQuery(), default);

        Assert.Equal((4, 3, 1, 3), (s.Total, s.Answered, s.Unanswered, s.People));
        Assert.Equal(2, s.ByRole[UserRole.Customer]);
        Assert.Equal(2, s.ByFeature[AiFeature.Chat]);
        Assert.Equal(1, s.ByFeature[AiFeature.TechnicianSuggestion]);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Summary_NothingAsked_AllZero()
    {
        var s = await _sut.SummaryAsync(new AiActivityQuery(), default);

        Assert.Equal((0, 0, 0, 0), (s.Total, s.Answered, s.Unanswered, s.People));
        Assert.Empty(s.ByRole);
    }

    // ----- Validator ------------------------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Validator_EndBeforeStart_Fails()
    {
        var result = new AiActivityQueryValidator().Validate(
            new AiActivityQuery { From = new DateOnly(2026, 11, 20), To = new DateOnly(2026, 11, 19) });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(AiActivityQuery.To));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Validator_SameStartAndEndDay_IsValid()
    {
        var result = new AiActivityQueryValidator().Validate(
            new AiActivityQuery { From = new DateOnly(2026, 11, 20), To = new DateOnly(2026, 11, 20) });

        Assert.True(result.IsValid);
    }
}
