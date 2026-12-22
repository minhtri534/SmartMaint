using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>
/// Audit 22/12: the staff member who approved a case hears about it only while they still work in the building; after
/// that the building's present staff do.
/// </summary>
public sealed class CaseStaffNoticeTests : CaseTestBase
{
    private readonly Staff _newStaff;

    public CaseStaffNoticeTests()
    {
        _newStaff = new Staff("newstaff", "newstaff", "hash", false);
        Db.Accounts.Add(_newStaff);
        Db.SaveChanges();
    }

    private long BuildingA => Db.Floors.Single(f => f.Id == RoomA.FloorId).BuildingId;

    private bool Told(Account user, string text) => Db.Notifications.Any(n => n.UserId == user.Id && n.Details.Contains(text));

    private async Task AddNewStaffAsync()
    {
        Db.StaffBuildingAssignments.Add(new StaffBuildingAssignment { StaffId = _newStaff.Id, BuildingId = BuildingA });
        await Db.SaveChangesAsync();
    }

    /// <summary>The staff member who approved the case is taken off the building; the new one takes over.</summary>
    private async Task StaffLeavesAsync()
    {
        await AddNewStaffAsync();
        Db.StaffBuildingAssignments.Remove(Db.StaffBuildingAssignments.Single(a => a.StaffId == Staff.Id));
        await Db.SaveChangesAsync();
    }

    private async Task AskForAnOutsidePartyAsync(long id)
    {
        As(Technician);
        await Sut.RequestDecisionAsync(id,
            new RequestDecisionRequest("The compressor is broken", "Needs a new compressor from the maker", Photo), default);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task RequestDecision_ApproverStillInTheBuilding_OnlyTheyAreTold()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        await AddNewStaffAsync();

        await AskForAnOutsidePartyAsync(id);

        Assert.True(Told(Staff, "asks to hand"));
        Assert.False(Told(_newStaff, "asks to hand"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task RequestDecision_ApproverLeftTheBuilding_TheNewStaffAreTold()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        await StaffLeavesAsync();

        await AskForAnOutsidePartyAsync(id);

        Assert.True(Told(_newStaff, "asks to hand"));
        Assert.False(Told(Staff, "asks to hand"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task AddCost_ApproverDeactivatedButStillAssigned_TheOtherStaffAreTold()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        await AddNewStaffAsync();
        Staff.Status = UserStatus.Deactivated;
        await Db.SaveChangesAsync();
        As(Technician);

        await Sut.AddCostAsync(id, new AddCostRequest("Capacitor", null, 150_000m, "R-102", null), default);

        Assert.True(Told(_newStaff, "added a cost"));
        Assert.False(Told(Staff, "added a cost"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task AcceptAndCancel_ApproverLeftTheBuilding_TheNewStaffAreTold()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        await StaffLeavesAsync();
        var third = new Staff("third", "third", "hash", false);
        Db.Accounts.Add(third);
        await Db.SaveChangesAsync();
        Db.StaffBuildingAssignments.Add(new StaffBuildingAssignment { StaffId = third.Id, BuildingId = BuildingA });
        await Db.SaveChangesAsync();

        As(Technician);
        await Sut.AcceptAsync(id, default);
        As(third);
        await Sut.CancelAsync(id, new ReasonRequest("The customer moved out"), default);

        Assert.True(Told(_newStaff, "accepted"));
        Assert.True(Told(_newStaff, "was cancelled"));
        Assert.False(Told(Staff, "accepted"));
        Assert.False(Told(Staff, "was cancelled"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task EmergencyNotAccepted_ApproverLeftTheBuilding_TheNewStaffAreTold()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(id, Approval(CasePriority.Emergency), default);
        await StaffLeavesAsync();
        Clock.Now = Clock.Now.AddMinutes(10);

        Me.IsAuthenticated = false;
        await new EmergencyWatch(Db, Notifications, Clock).RunOnceAsync(default);

        Assert.True(Told(_newStaff, "Call them or reassign"));
        Assert.False(Told(Staff, "Call them or reassign"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task LateEmergencyClosed_ApproverLeftTheBuilding_TheNewStaffAreAskedForTheReport()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(id, Approval(CasePriority.Emergency), default);
        As(Technician);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        Clock.Now = Clock.Now.AddHours(3);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        var form = await EditOfAsync(id);
        await StaffLeavesAsync();
        var closer = new Staff("closer", "closer", "hash", false);
        Db.Accounts.Add(closer);
        await Db.SaveChangesAsync();
        Db.StaffBuildingAssignments.Add(new StaffBuildingAssignment { StaffId = closer.Id, BuildingId = BuildingA });
        await Db.SaveChangesAsync();

        As(closer);
        await Sut.EditAsync(id, form with { StatusChange = EditStatusChange.Close }, default);

        Assert.True(Told(_newStaff, "post-incident report"));
        Assert.False(Told(Staff, "post-incident report"));
    }
}
