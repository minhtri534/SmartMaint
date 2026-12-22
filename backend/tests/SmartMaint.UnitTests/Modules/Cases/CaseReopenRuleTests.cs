using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>
/// Audit 22/12: what a case needs before it goes on: a technician who still works here, an asset still in service, a
/// start time and a deadline, and an open case to add a repeated request to.
/// </summary>
public sealed class CaseReopenRuleTests : CaseTestBase
{
    private readonly Staff _backup;

    public CaseReopenRuleTests()
    {
        _backup = new Staff("backup", "backup", "hash", false);
        Db.Accounts.Add(_backup);
        Db.SaveChanges();
        Db.StaffBuildingAssignments.Add(new StaffBuildingAssignment
        {
            StaffId = _backup.Id, BuildingId = Db.Floors.Single(f => f.Id == RoomA.FloorId).BuildingId,
        });
        Db.SaveChanges();
    }

    private Case Stored(long id) => Db.Cases.Single(c => c.Id == id);

    private bool Told(Account user, string text) => Db.Notifications.Any(n => n.UserId == user.Id && n.Details.Contains(text));

    private async Task DeactivateAsync(Account account)
    {
        account.Status = UserStatus.Deactivated;
        await Db.SaveChangesAsync();
    }

    private static readonly ReasonRequest StillWarm = new("Still warm after a day");

    // ----- the technician left -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Reopen_TechnicianStillActive_GoesBackToThem()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);

        var result = await Sut.ReopenAsync(id, StillWarm, default);

        Assert.Equal(Technician.Id, result.Technician!.Id);
        Assert.False(Told(_backup, "has no technician"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Reopen_TechnicianDeactivated_HasNobodyAndTheStaffAreTold()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        await DeactivateAsync(Technician);

        var result = await Sut.ReopenAsync(id, StillWarm, default);

        Assert.Equal(CaseStatus.Reopened, result.Status);
        Assert.Null(result.Technician);
        Assert.True(Told(_backup, "has no technician"));
        Assert.False(Told(Technician, "was reopened"));
        Assert.True(Told(Customer, "was reopened"));

        var again = await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);
        Assert.Equal(Technician2.Id, again.Technician!.Id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task AcceptNotFixed_TechnicianDeactivated_HasNobodyAndTheStaffAreTold()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        As(Customer);
        await Sut.ReportNotFixedAsync(id, StillWarm, default);
        await DeactivateAsync(Technician);
        As(Staff);

        var result = await Sut.AcceptNotFixedAsync(id, default);

        Assert.Null(result.Technician);
        Assert.True(Told(_backup, "has no technician"));
        Assert.False(Told(Technician, "was reopened"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task EditContinue_TechnicianDeactivated_WaitsAtApprovedForANewOne()
    {
        Technician.HourlyRate = 100_000m;
        var id = await CaseAtAsync(CaseStatus.InProgress);
        Clock.Now = Clock.Now.AddHours(2);
        As(Staff);
        await Sut.OutsourceAsync(id, default);
        await DeactivateAsync(Technician);

        var result = await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Continue }, default);

        Assert.Equal(CaseStatus.Approved, result.Status);
        Assert.Null(result.Technician);
        Assert.Null(Stored(id).ClockStartedAt);
        Assert.True(Told(_backup, "has no technician"));

        // The hours already worked stay billed when someone else takes it.
        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);
        Assert.Equal(200_000m, Db.Costs.Single(x => x.CaseId == id).Amount);
    }

    // ----- the asset or the room is gone -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task ReopenAndReportNotFixed_AssetRetired_AreRefused()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        AcInRoomA.RetiredAt = Clock.Now;
        await Db.SaveChangesAsync();

        As(Staff);
        Assert.DoesNotContain(CaseAction.Reopen, (await Sut.GetAsync(id, default)).AllowedActions);
        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.ReopenAsync(id, StillWarm, default)));
        As(Customer);
        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.ReportNotFixedAsync(id, StillWarm, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task NotFixedReport_RoomDeletedAfterIt_CanOnlyBeDeclined()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        As(Customer);
        await Sut.ReportNotFixedAsync(id, StillWarm, default);
        RoomA.DeletedAt = Clock.Now;
        await Db.SaveChangesAsync();
        As(Staff);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.AcceptNotFixedAsync(id, default)));
        var result = await Sut.DeclineNotFixedAsync(id, new ReasonRequest("The room is no longer in use"), default);

        Assert.Equal(CaseStatus.Closed, result.Status);
    }

    // ----- outsourced before the start, then continued -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task EditContinue_OutsourcedBeforeTheStart_StartsTheWorkWithItsDeadline()
    {
        var id = await CaseAtAsync(CaseStatus.Accepted);
        As(Staff);
        await Sut.OutsourceAsync(id, default);
        Clock.Now = Clock.Now.AddHours(1);

        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Continue }, default);

        var c = Stored(id);
        Assert.Equal((Clock.Now, Clock.Now.AddHours(24), Clock.Now), (c.StartedAt, c.DueAt, c.ClockStartedAt));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task EditContinue_OutsourcedAfterTheStart_KeepsTheFirstStartAndDeadline()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var (started, due) = (Stored(id).StartedAt, Stored(id).DueAt);
        As(Staff);
        await Sut.OutsourceAsync(id, default);
        Clock.Now = Clock.Now.AddHours(1);

        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Continue }, default);

        Assert.Equal((started, due), (Stored(id).StartedAt, Stored(id).DueAt));
    }

    // ----- a repeated request -----

    private async Task<string?> RejectAsRepeatAsync(long target, bool addAsTask)
    {
        As(Customer2);
        var repeat = (await Sut.CreateAsync(NewRequest(NotCooling, CorridorA), default)).Id;
        As(Staff);
        var request = new RejectCaseRequest(
            RejectReason.Duplicate, "The same AC is already being repaired", new DuplicateOfRequest(target, addAsTask, false, true));
        try
        {
            await Sut.RejectAsync(repeat, request, default);
            return null;
        }
        catch (SmartMaint.Api.Common.Errors.AppException e)
        {
            return e.Code;
        }
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task RejectDuplicate_AsATaskOfACompletedCase_Throws()
    {
        var main = await CaseAtAsync(CaseStatus.Completed);

        Assert.Equal("case.duplicate_target_completed", await RejectAsRepeatAsync(main, addAsTask: true));
        Assert.Single(Db.CaseTasks.Where(t => t.CaseId == main).ToList());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task RejectDuplicate_OfACompletedCaseWithoutATask_OnlyFollowsIt()
    {
        var main = await CaseAtAsync(CaseStatus.Completed);

        Assert.Null(await RejectAsRepeatAsync(main, addAsTask: false));
        Assert.Equal(Customer2.Id, Assert.Single((await Sut.GetAsync(main, default)).Followers).Id);
    }
}
