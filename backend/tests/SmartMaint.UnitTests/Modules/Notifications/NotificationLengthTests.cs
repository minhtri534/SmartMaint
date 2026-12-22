using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Notifications;

/// <summary>Audit 22/12: a message longer than its column (500) is shortened, so the action that sends it never fails.</summary>
public sealed class NotificationLengthTests : CaseTestBase
{
    private async Task<string> SentAsync(string details)
    {
        Notifications.Send([Manager.Id], details);
        await Db.SaveChangesAsync();
        return Db.Notifications.Single(n => n.UserId == Manager.Id).Details;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Send_ShortText_IsKept() => Assert.Equal("Plan approved.", await SentAsync("Plan approved."));

    [Theory]
    [InlineData(500, false)]
    [InlineData(501, true)]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Send_AroundTheLimit_IsShortenedOnlyWhenTooLong(int length, bool shortened)
    {
        var details = await SentAsync(new string('x', length));

        Assert.Equal(500, details.Length);
        Assert.Equal(shortened, details.EndsWith('…'));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Send_CutInTheMiddleOfAnEmoji_DropsTheWholeEmoji()
    {
        // Half an emoji is not valid text: Postgres would refuse it.
        var details = await SentAsync(new string('x', 498) + "\U0001F600" + new string('x', 20));

        Assert.Equal(new string('x', 498) + "…", details);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task AcceptNotFixed_LongestReason_FitsTheColumn()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        As(Customer);
        await Sut.ReportNotFixedAsync(id, new ReasonRequest(new string('x', 500)), default);
        As(Staff);

        await Sut.AcceptNotFixedAsync(id, default);

        Assert.All(Db.Notifications.ToList(), n => Assert.True(n.Details.Length <= 500));
    }
}
