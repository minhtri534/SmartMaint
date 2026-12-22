using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Modules.AssetChanges.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>Audit 22/12: a setup request is saved, sent, approved and rejected only as the user saw it.</summary>
public sealed class SetupRequestVersionTests : SetupRequestTestBase
{
    private ChangeItemRequest NewRoom(string name) => Line(AssetChangeKind.AddRoom, "n1") with { FloorId = Floor5.Id, Name = name };

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task SaveSendApprove_WithTheVersionOnScreen_Works()
    {
        var draft = await DraftAsync(NewRoom("503"));

        var saved = await Sut.UpdateAsync(draft.Id, List(NewRoom("504")) with { Version = draft.Version }, default);
        Assert.Equal(draft.Version + 1, saved.Version);
        var sent = await Sut.SubmitAsync(draft.Id, default, saved.Version);
        As(Manager);
        var approved = await Sut.ApproveAsync(draft.Id, default, sent.Version);

        Assert.Equal(AssetChangeListStatus.Approved, approved.Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task ApproveOrReject_RequestChangedAfterTheManagerReadIt_IsRefused()
    {
        var id = await SentAsync(NewRoom("503"));
        var read = (await Sut.GetAsync(id, default)).Version;
        As(Staff);
        await Sut.WithdrawAsync(id, default);
        await Sut.UpdateAsync(id, List(Line(AssetChangeKind.RetireAsset, "n1") with { AssetId = Ac501.Id }), default);
        await Sut.SubmitAsync(id, default);

        As(Manager);
        Assert.Equal("data.changed", await ErrorCodeAsync(() => Sut.ApproveAsync(id, default, read)));
        Assert.Equal("data.changed", await ErrorCodeAsync(() =>
            Sut.RejectAsync(id, new RejectChangeListRequest("The room does not exist.", read), default)));
        Assert.Null(Db.Assets.Single(a => a.Id == Ac501.Id).RetiredAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Save_FromAnOldTab_IsRefusedAndKeepsTheLines()
    {
        var draft = await DraftAsync(NewRoom("503"));
        await Sut.UpdateAsync(draft.Id, List(NewRoom("504")), default); // same title: only the lines changed

        Assert.Equal("data.changed", await ErrorCodeAsync(() =>
            Sut.UpdateAsync(draft.Id, List(NewRoom("505")) with { Version = draft.Version }, default)));
        Assert.Equal("504", Assert.Single((await Sut.GetAsync(draft.Id, default)).Items).Name);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Save_LineSentBackWithItsTime_StaysOldAndANewLineIsFine()
    {
        var draft = await DraftAsync(EditAc() with { Name = "AC 501 new" });
        Clock.Now = Clock.Now.AddHours(1);
        Ac501.WarrantyEndDate = new DateOnly(2029, 1, 1);
        await Db.SaveChangesAsync();
        var line = Assert.Single(draft.Items);

        // The autosave of another edit sends the old line again: it is still old.
        var again = await Sut.UpdateAsync(draft.Id,
            List(EditAc() with { Name = "AC 501 new", TargetUpdatedAt = line.TargetUpdatedAt }), default);
        Assert.Contains("since this line was written", Assert.Single(again.Items).Problem);

        // Undone and made again on the asset as it is now.
        var redone = await Sut.UpdateAsync(draft.Id, List(EditAc() with { Name = "AC 501 new" }), default);
        Assert.Null(Assert.Single(redone.Items).Problem);
        // A time from the future does not switch the check off.
        var future = await Sut.UpdateAsync(draft.Id, List(EditAc() with { TargetUpdatedAt = Clock.Now.AddYears(1) }), default);
        Assert.Equal(Clock.Now, Assert.Single(future.Items).TargetUpdatedAt);
    }
}
