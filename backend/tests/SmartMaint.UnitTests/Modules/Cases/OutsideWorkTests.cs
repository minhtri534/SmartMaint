using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Assets;
using SmartMaint.Api.Modules.Assets.Dtos;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Cases.Validators;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>
/// F5: assessment, decision board, the hand-over to an outside party and its tasks (meeting 07/11).
/// </summary>
public sealed class OutsideWorkTests : CaseTestBase
{
    private bool Told(Account user, string text) => Db.Notifications.Any(n => n.UserId == user.Id && n.Details.Contains(text));

    private static RequestDecisionRequest Assessment() =>
        new("Compressor bearing worn, trips after ten minutes", "Needs a new compressor from the maker", Photo);

    /// <summary>A case on the AC of room 501, in progress, then waiting for the staff's decision.</summary>
    private async Task<long> WaitingDecisionAsync()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Db.Cases.Single(c => c.Id == id).AssetId = AcInRoomA.Id;
        await Db.SaveChangesAsync();
        As(Technician);
        await Sut.RequestDecisionAsync(id, Assessment(), default);
        As(Staff);
        return id;
    }

    // ----- assessment -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task RequestDecision_Technician_WaitsForTheStaffWithTheAssessment()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);

        var result = await Sut.RequestDecisionAsync(id, Assessment(), default);

        Assert.Equal(CaseStatus.OnHold, result.Status);
        Assert.Equal(HoldReason.WaitingStaffDecision, result.HoldReason);
        Assert.Equal("Needs a new compressor from the maker", result.Assessment!.Cause); // meeting 07/11: description + reason
        Assert.Contains(result.Photos, p => p.Kind == CaseImageKind.Assessment);
        Assert.DoesNotContain(CaseAction.Resume, result.AllowedActions); // the staff decide, not the technician
        Assert.True(Told(Staff, "asks to hand"));
        var request = Assert.Single(Db.CaseOutsideRequests.Where(r => r.CaseId == id).ToList());
        Assert.Equal((Technician.Id, Clock.Now, null), (request.RequestedById, request.RequestedAt, request.HandedOverAt));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task RequestDecision_SecondTime_AddsARequestAndKeepsTheFirst()
    {
        var id = await WaitingDecisionAsync();
        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Continue }, default); // do it in the house
        Clock.Now = Clock.Now.AddHours(1);
        As(Technician);

        var result = await Sut.RequestDecisionAsync(id,
            new RequestDecisionRequest("The gas leaks from the coil too", "Needs a welder with a licence", Photo), default);

        Assert.Equal(new AssessmentResponse("The gas leaks from the coil too", "Needs a welder with a licence", Clock.Now), result.Assessment);
        Assert.Equal(["Needs a new compressor from the maker", "Needs a welder with a licence"],
            Db.CaseOutsideRequests.Where(r => r.CaseId == id).OrderBy(r => r.Id).Select(r => r.Reason).ToList());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void RequestDecisionValidator_WithoutPhoto_Fails()
    {
        var result = new RequestDecisionRequestValidator().Validate(Assessment() with { Photos = [] });

        Assert.Contains(result.Errors, e => e.PropertyName == "Photos");
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void RequestDecisionValidator_DescriptionOfTenCharacters_IsTheMinimum()
    {
        var validator = new RequestDecisionRequestValidator();

        Assert.False(validator.Validate(Assessment() with { Description = new string('d', 9) }).IsValid);
        Assert.True(validator.Validate(Assessment() with { Description = new string('d', 10) }).IsValid);
    }

    // ----- decision board -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task DecisionInfo_ThirdRepairInAYearOutOfWarranty_SuggestsReplacing()
    {
        for (var i = 0; i < 2; i++)
        {
            Db.Cases.Single(c => c.Id == (CaseAtAsync(CaseStatus.Closed).GetAwaiter().GetResult())).AssetId = AcInRoomA.Id;
        }

        await Db.SaveChangesAsync();
        var id = await WaitingDecisionAsync();

        var info = (await Sut.GetAsync(id, default)).DecisionInfo!;

        Assert.Equal(3, info.RepairsLast12Months);
        Assert.True(info.SuggestReplace);
        Assert.Contains(info.Reasons, r => r.Contains("3 repairs"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task DecisionInfo_WarrantyEndsToday_SendsToTheManufacturerInstead()
    {
        AcInRoomA.WarrantyEndDate = DateOnly.FromDateTime(Clock.Now.ToOffset(TimeSpan.FromHours(7)).DateTime);
        await Db.SaveChangesAsync();
        var id = await WaitingDecisionAsync();

        var info = (await Sut.GetAsync(id, default)).DecisionInfo!;

        Assert.True(info.UnderWarranty);
        Assert.False(info.SuggestReplace);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task DecisionInfo_Customer_IsNotShown()
    {
        var id = await WaitingDecisionAsync();
        As(Customer);

        var result = await Sut.GetAsync(id, default);

        Assert.Null(result.DecisionInfo);
        Assert.Null(result.Assessment); // meeting 07/11: how the work is done is not for the customer
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Get_Customer_SeesNoOutsidePartyPhotosOrRequestText()
    {
        var id = await WaitingDecisionAsync();
        As(Customer);

        var result = await Sut.GetAsync(id, default);

        Assert.DoesNotContain(result.Photos, p => p.Kind == CaseImageKind.Assessment);
        Assert.DoesNotContain(result.History, h => h.Reason?.Contains("compressor") == true);
        Assert.Contains(result.History, h => h.Reason == CaseHistoryTags.NeedsDecision); // the step stays, without the text
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Get_StaffOfTheBuilding_StillSeesTheOutsidePartyPhotosAndText()
    {
        var id = await WaitingDecisionAsync();

        var result = await Sut.GetAsync(id, default);

        Assert.Contains(result.Photos, p => p.Kind == CaseImageKind.Assessment);
        Assert.Contains(result.History, h => h.Reason == $"{CaseHistoryTags.NeedsDecision}: Needs a new compressor from the maker");
    }

    // ----- outside party (meeting 07/11: only the hand-over is recorded, the party's tasks are marked) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Outsource_AfterTheAssessment_WaitsForTheOutsidePartyAndTellsTheTechnician()
    {
        var id = await WaitingDecisionAsync();

        var result = await Sut.OutsourceAsync(id, default);

        Assert.Equal(CaseStatus.OnHold, result.Status);
        Assert.Equal(HoldReason.WaitingThirdParty, result.HoldReason);
        Assert.Empty(result.ThirdParties); // nothing about the party itself is recorded (kept empty for the web deployed before)
        Assert.True(Told(Technician, "handed to an outside party"));
        Assert.DoesNotContain(CaseAction.Outsource, result.AllowedActions);
        var request = Assert.Single(Db.CaseOutsideRequests.Where(r => r.CaseId == id).ToList()); // the answer to the request
        Assert.Equal((Technician.Id, Staff.Id, Clock.Now), (request.RequestedById, request.HandedOverById, request.HandedOverAt));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Outsource_WithoutARequest_IsARowOfItsOwnAndNoAssessment()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Staff);

        var result = await Sut.OutsourceAsync(id, default);

        Assert.Null(result.Assessment);
        Assert.Null(result.DecisionInfo);
        var row = Assert.Single(Db.CaseOutsideRequests.Where(r => r.CaseId == id).ToList());
        Assert.Null(row.RequestedAt);
        Assert.Equal((Staff.Id, Clock.Now), (row.HandedOverById, row.HandedOverAt));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Outsource_AfterTheStaffLetTheTechnicianContinue_DoesNotAnswerTheOldRequest()
    {
        var id = await WaitingDecisionAsync();
        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Continue }, default);

        var result = await Sut.OutsourceAsync(id, default);

        Assert.Equal("Needs a new compressor from the maker", result.Assessment!.Cause); // still the latest request
        var rows = Db.CaseOutsideRequests.Where(r => r.CaseId == id).OrderBy(r => r.Id).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Null(rows[0].HandedOverAt);
        Assert.Null(rows[1].RequestedAt);
        Assert.NotNull(rows[1].HandedOverAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Outsource_WhileInProgress_PutsTheCaseOnHold()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Staff);

        var result = await Sut.OutsourceAsync(id, default);

        Assert.Equal(CaseStatus.OnHold, result.Status);
        Assert.Equal(HoldReason.WaitingThirdParty, result.HoldReason);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Outsource_BeforeTheTechnicianAccepted_Throws()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Staff);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.OutsourceAsync(id, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task SetTaskThirdParty_Staff_MarksItDoneByTheOutsideParty()
    {
        var id = await WaitingDecisionAsync();
        await Sut.OutsourceAsync(id, default);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;

        var result = await Sut.SetTaskThirdPartyAsync(id, taskId, new SetTaskThirdPartyRequest(true), default);

        var task = Assert.Single(result.Tasks);
        Assert.Equal(TaskDoneBy.ThirdParty, task.DoneBy);
        Assert.Equal(CaseTaskStatus.Pass, task.Status);
        Assert.Equal(Clock.Now, task.DoneAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdateTask_DoneByTheOutsideParty_TheTechnicianCannotChangeIt()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Staff);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;
        await Sut.SetTaskThirdPartyAsync(id, taskId, new SetTaskThirdPartyRequest(true), default);
        As(Technician);

        Assert.Equal("case.task_third_party", await ErrorCodeAsync(() => Sut.UpdateTaskAsync(id, taskId,
            new UpdateTaskRequest(CaseTaskStatus.Pass, null, null, null, false), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SetTaskThirdParty_Unmarked_GoesBackToTheTechnician()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Staff);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;
        await Sut.SetTaskThirdPartyAsync(id, taskId, new SetTaskThirdPartyRequest(true), default);

        var result = await Sut.SetTaskThirdPartyAsync(id, taskId, new SetTaskThirdPartyRequest(false), default);

        var task = Assert.Single(result.Tasks);
        Assert.Null(task.DoneBy);
        Assert.Equal(CaseTaskStatus.Pending, task.Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task SetTaskThirdParty_TaskTheTechnicianRecorded_KeepsTheirResult()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;
        As(Technician);
        await Sut.UpdateTaskAsync(id, taskId,
            new UpdateTaskRequest(CaseTaskStatus.Pass, null, [new TaskPhotoRequest(Photo[0], "After")], null, false), default);
        As(Staff);

        Assert.Equal("case.task_has_result", await ErrorCodeAsync(() =>
            Sut.SetTaskThirdPartyAsync(id, taskId, new SetTaskThirdPartyRequest(true), default)));
        var task = (await Sut.GetAsync(id, default)).Tasks.Single();
        Assert.Equal(CaseTaskStatus.Pass, task.Status);
        Assert.Equal(TaskDoneBy.Technician, task.DoneBy);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SetTaskThirdParty_CompletedCase_MarkYesGiveBackNo()
    {
        var id = await CaseAtAsync(CaseStatus.Completed);
        As(Staff);
        var taskId = (await Sut.GetAsync(id, default)).Tasks.Single().Id;

        // A task still without a result can be marked after the report; it cannot go back to a finished technician.
        await Sut.SetTaskThirdPartyAsync(id, taskId, new SetTaskThirdPartyRequest(true), default);

        Assert.Equal("case.task_give_back_completed", await ErrorCodeAsync(() =>
            Sut.SetTaskThirdPartyAsync(id, taskId, new SetTaskThirdPartyRequest(false), default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task EditContinue_AfterTheOutsideParty_TheTechnicianGoesOn()
    {
        var id = await WaitingDecisionAsync();
        await Sut.OutsourceAsync(id, default);

        var result = await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Continue }, default);

        Assert.Equal(CaseStatus.InProgress, result.Status);
        Assert.Null(result.HoldReason);
    }
}
