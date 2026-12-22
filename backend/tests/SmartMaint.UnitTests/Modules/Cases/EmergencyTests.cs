using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Cases.Validators;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>F4 emergency: intake, acknowledgement and escalation, lowering it with Edit, milestones, 24/7 clock, report.</summary>
public sealed class EmergencyTests : CaseTestBase
{
    private readonly Staff _backup;

    public EmergencyTests()
    {
        _backup = new Staff("backup", "backup", "hash", false);
        Db.Accounts.Add(_backup);
        Db.SaveChanges();
        Db.StaffBuildingAssignments.Add(new StaffBuildingAssignment
        {
            StaffId = _backup.Id,
            BuildingId = Db.Floors.Single(f => f.Id == RoomA.FloorId).BuildingId,
            IsPrimary = false,
        });
        Db.SaveChanges();
    }

    /// <summary>The watch job runs with nobody signed in (nobody is skipped as "the actor").</summary>
    private async Task<int> RunWatchAsync()
    {
        Me.IsAuthenticated = false;
        var sent = await new EmergencyWatch(Db, Notifications, Clock).RunOnceAsync(default);
        Me.IsAuthenticated = true;
        return sent;
    }

    private bool Told(Account user, string text) => Db.Notifications.Any(n => n.UserId == user.Id && n.Details.Contains(text));

    /// <summary>
    /// An emergency nobody has acknowledged yet (what a dangerous failed checklist item makes: a customer's emergency
    /// waits for the staff's approval), driven to <paramref name="target"/> by the staff and the technician. At Approved,
    /// <paramref name="named"/> = the staff already named the technician (with Edit).
    /// </summary>
    private async Task<long> EmergencyAtAsync(CaseStatus target, bool named = false)
    {
        var id = (await NewCaseAsync()).Id;
        var entity = Db.Cases.Single(c => c.Id == id);
        entity.Status = CaseStatus.Approved;
        CaseService.EnterEmergency(entity, Db.PriorityLevels.Single(p => p.Code == CasePriority.Emergency), Clock.GetUtcNow(), acknowledged: false);
        entity.Tasks.Add(new SmartMaint.Api.Entities.Maintenance.CaseTask
        {
            Name = entity.Title,
            Status = SmartMaint.Api.Entities.Maintenance.CaseTaskStatus.Pending,
        });
        entity.History.Add(new CaseStatusHistory { NewStatus = CaseStatus.Approved, ChangedById = Staff.Id, ChangedAt = Clock.GetUtcNow() });
        await Db.SaveChangesAsync();
        if (target == CaseStatus.Approved && !named)
        {
            return id;
        }

        As(Staff);
        await Sut.AcknowledgeAsync(id, default);
        await Sut.ReassignAsync(id, new ReassignRequest(Technician.Id), default);
        if (target == CaseStatus.Approved)
        {
            return id;
        }

        As(Technician);
        await Sut.AcceptAsync(id, default);
        if (target == CaseStatus.Accepted)
        {
            return id;
        }

        await Sut.StartAsync(id, default);
        if (target == CaseStatus.InProgress)
        {
            return id;
        }

        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        if (target == CaseStatus.Completed)
        {
            return id;
        }

        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Close }, default);
        return id;
    }

    // ----- intake + acknowledgement -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Create_CustomerChoosesEmergency_TellsEveryStaffMemberOfTheBuilding()
    {
        As(Customer);

        await Sut.CreateAsync(NewRequest(NotCooling, RoomA) with { Urgency = CasePriority.Emergency }, default);

        Assert.True(Told(Staff, "EMERGENCY request"));
        Assert.True(Told(_backup, "EMERGENCY request"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Acknowledge_Staff_TakesChargeAndTheButtonGoes()
    {
        var id = await EmergencyAtAsync(CaseStatus.Approved);
        Clock.Now = Clock.Now.AddMinutes(4);
        As(Staff);

        var result = await Sut.AcknowledgeAsync(id, default);

        Assert.Equal(Clock.Now, result.Emergency!.AcknowledgedAt);
        Assert.Equal(Staff.Id, result.Staff!.Id);
        Assert.DoesNotContain(CaseAction.Acknowledge, result.AllowedActions);
        Assert.Equal(2, result.History.Count); // meeting 07/11: no new row, the time is on the case
        Assert.True(Told(Customer, "is handling your emergency"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Acknowledge_NormalCase_IsNotAllowed()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.AcknowledgeAsync(id, default)));
    }

    // ----- escalation clocks -----

    // ----- a customer's Emergency request still waiting for review (03/12) -----

    private async Task<long> PendingEmergencyAsync(CasePriority urgency = CasePriority.Emergency)
    {
        As(Customer);
        return (await Sut.CreateAsync(NewRequest(NotCooling, RoomA) with { Urgency = urgency }, default)).Id;
    }

    private const string StillWaiting = "is still waiting for review";
    private const string NobodyReviewed = "nobody has reviewed it";

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Watch_PendingEmergencyRequest_RemindsEveryStaffMemberAtTenMinutesOnce()
    {
        await PendingEmergencyAsync();

        Clock.Now = Clock.Now.AddMinutes(9);
        Assert.Equal(0, await RunWatchAsync());

        Clock.Now = Clock.Now.AddMinutes(1);
        Assert.Equal(1, await RunWatchAsync());
        Assert.True(Told(Staff, $"{StillWaiting} after 10 min"));
        Assert.True(Told(_backup, $"{StillWaiting} after 10 min")); // primary and backup alike
        Assert.False(Told(Manager, NobodyReviewed));
        Assert.Equal(0, await RunWatchAsync());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Watch_PendingEmergencyRequest_TellsTheManagersAtThirtyMinutesOnce()
    {
        await PendingEmergencyAsync();
        Clock.Now = Clock.Now.AddMinutes(29);
        Assert.Equal(1, await RunWatchAsync()); // the staff only
        Assert.False(Told(Manager, NobodyReviewed));

        Clock.Now = Clock.Now.AddMinutes(1);
        Assert.Equal(1, await RunWatchAsync());
        Assert.True(Told(Manager, $"{NobodyReviewed} for 30 min"));
        Assert.Equal(0, await RunWatchAsync());
        Assert.Equal(1, Db.Notifications.Count(n => n.UserId == Staff.Id && n.Details.Contains(StillWaiting)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Watch_PendingEmergencyRequestForThirtyMinutes_TellsStaffAndManagersInOneRun()
    {
        await PendingEmergencyAsync();
        Clock.Now = Clock.Now.AddMinutes(45);

        Assert.Equal(2, await RunWatchAsync());
        Assert.True(Told(Staff, StillWaiting));
        Assert.True(Told(Manager, NobodyReviewed));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Watch_EmergencyRequestApprovedOrRejectedInTime_IsNotChasedAsWaiting()
    {
        var approved = await PendingEmergencyAsync();
        var rejected = await PendingEmergencyAsync();
        Clock.Now = Clock.Now.AddMinutes(5);
        As(Staff);
        var result = await Sut.ApproveAsync(approved, Approval(CasePriority.Emergency), default);
        await Sut.RejectAsync(rejected, new RejectCaseRequest(RejectReason.OutOfScope, "Not part of the building services"), default);
        Clock.Now = Clock.Now.AddMinutes(40);

        await RunWatchAsync();

        Assert.NotNull(result.Emergency!.AcknowledgedAt); // approval keeps today's rule: clock started, acknowledged
        Assert.DoesNotContain(Db.Notifications, n => n.Details.Contains(StillWaiting) || n.Details.Contains(NobodyReviewed));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Watch_PendingRequestOfAnotherUrgency_ChasesNobody()
    {
        await PendingEmergencyAsync(CasePriority.High);
        Clock.Now = Clock.Now.AddMinutes(45);

        Assert.Equal(0, await RunWatchAsync());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Watch_NotAcknowledged_BackupIsToldAtTenMinutesOnce()
    {
        await EmergencyAtAsync(CaseStatus.Approved);

        Clock.Now = Clock.Now.AddMinutes(9);
        Assert.Equal(0, await RunWatchAsync());

        Clock.Now = Clock.Now.AddMinutes(1);
        Assert.Equal(1, await RunWatchAsync());
        Assert.True(Told(_backup, "has not been acknowledged for 10 min"));
        Assert.Equal(0, await RunWatchAsync());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Watch_NotAcknowledgedForThirtyMinutes_TellsTheManager()
    {
        await EmergencyAtAsync(CaseStatus.Approved);
        Clock.Now = Clock.Now.AddMinutes(30);

        await RunWatchAsync();

        Assert.True(Told(Manager, "nobody has acknowledged it"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Watch_AcknowledgedInTime_ChasesNobody()
    {
        var id = await EmergencyAtAsync(CaseStatus.Approved);
        Clock.Now = Clock.Now.AddMinutes(5);
        As(Staff);
        await Sut.AcknowledgeAsync(id, default);
        Clock.Now = Clock.Now.AddMinutes(30);

        Assert.Equal(0, await RunWatchAsync());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Watch_TechnicianNotAcceptingForTenMinutes_IsReminded()
    {
        await EmergencyAtAsync(CaseStatus.Approved, named: true);
        Clock.Now = Clock.Now.AddMinutes(10);

        await RunWatchAsync();

        Assert.True(Told(Technician, "still waits for you to accept it"));
        Assert.True(Told(Staff, "has not accepted EMERGENCY"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Watch_ManagerTold_RecordsBothAlertsAndNeverRepeatsThem()
    {
        var id = await EmergencyAtAsync(CaseStatus.Approved);
        Clock.Now = Clock.Now.AddMinutes(30);

        Assert.Equal(2, await RunWatchAsync()); // the backup staff and the managers in one run
        Clock.Now = Clock.Now.AddMinutes(1);
        Assert.Equal(0, await RunWatchAsync());

        Assert.Equal([CaseAlertKind.BackupAlert, CaseAlertKind.ManagerAlert],
            Db.CaseAlerts.Where(a => a.CaseId == id).Select(a => a.Kind).ToList().Order());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Watch_AnotherTechnicianNamed_RemindsThatOneToo()
    {
        var id = await EmergencyAtAsync(CaseStatus.Approved, named: true);
        Clock.Now = Clock.Now.AddMinutes(10);
        Assert.Equal(1, await RunWatchAsync());
        Assert.Equal(0, await RunWatchAsync()); // once

        As(Staff);
        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);

        Assert.Equal(1, await RunWatchAsync());
        Assert.Equal(0, await RunWatchAsync());
        Assert.True(Told(Technician2, "still waits for you to accept it"));
    }

    // ----- not an emergency after all: the staff lowers the urgency with Edit (meeting 07/11) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Edit_LowerUrgencyOfAnEmergency_MovesTheCaseToF3WithoutADeadline()
    {
        var id = await EmergencyAtAsync(CaseStatus.Approved);

        // Audit 22/12: outside the emergency flow it needs a planned start, its expected due time is counted from it.
        var result = await Sut.EditAsync(
            id, await EditOfAsync(id) with { Urgency = CasePriority.High, PlannedStartAt = Clock.Now.AddHours(1) }, default);

        Assert.False(result.IsEmergencyFlow);
        Assert.Null(result.Emergency);
        Assert.Null(result.DueAt);
        Assert.Equal(Clock.Now.AddHours(1 + 8), result.ExpectedDueAt);
        Assert.Equal(CaseStatus.Approved, result.Status);
        Assert.Contains(CaseAction.Edit, result.AllowedActions);
        Assert.DoesNotContain(CaseAction.Acknowledge, result.AllowedActions);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Edit_EmergencyOfAnotherBuilding_IsNotFound()
    {
        var id = await EmergencyAtAsync(CaseStatus.Approved);
        var edit = await EditOfAsync(id);
        As(StaffB);

        Assert.Equal("case.not_found", await ErrorCodeAsync(() => Sut.EditAsync(id, edit with { Urgency = CasePriority.Low }, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Edit_EmergencyKeptAsEmergency_KeepsTheTwentyFourSevenClock()
    {
        var id = await EmergencyAtAsync(CaseStatus.Approved);
        var due = (await Sut.GetAsync(id, default)).DueAt;
        Clock.Now = Clock.Now.AddMinutes(20);

        var result = await Sut.EditAsync(id, await EditOfAsync(id), default);

        Assert.True(result.IsEmergencyFlow);
        Assert.Equal(due, result.DueAt);
    }

    // ----- log, made safe, 24/7 clock -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task AddLog_ThirdPartyCalled_IsInTheHistoryAndTellsTheTechnician()
    {
        var id = await EmergencyAtAsync(CaseStatus.Approved, named: true);
        As(Staff);

        var result = await Sut.AddLogAsync(id, new EmergencyLogRequest(EmergencyLogKind.ThirdParty, "Plumbing contractor, 0901 234 567, in 30 min"), default);

        Assert.StartsWith("Third party called:", result.History.Last().Reason);
        Assert.Equal(CaseEventType.LogThirdParty, Db.CaseStatusHistory.OrderBy(h => h.Id).Last().EventType);
        Assert.True(Told(Technician, "Plumbing contractor"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task SlaReminder_EmergencyNotYetAssigned_IsOverdueTwoHoursAfterTheReport()
    {
        await EmergencyAtAsync(CaseStatus.Approved);
        var reminder = new SlaReminder(Db, Notifications, Clock);
        Clock.Now = Clock.Now.AddHours(2);

        await reminder.RunOnceAsync(default);

        Assert.True(Told(Manager, "is past its deadline"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task EditReopen_Emergency_RestartsTheTwentyFourSevenClock()
    {
        var id = await EmergencyAtAsync(CaseStatus.Closed);
        Clock.Now = Clock.Now.AddDays(1);

        var result = await Sut.ReopenAsync(id, new ReasonRequest("Water is leaking again from the joint"), default);

        Assert.Equal(Clock.Now.AddHours(2), result.DueAt);
    }

    // ----- post-incident report -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task IncidentReport_ClosedEmergency_IsSaved()
    {
        var id = await EmergencyAtAsync(CaseStatus.Closed);

        var result = await Sut.WriteIncidentReportAsync(id, new IncidentReportRequest(
            "Corridor floor wet for an hour", "Old pipe joints in restrooms", IncidentFollowUp.PreventivePlan), default);

        Assert.Equal(IncidentFollowUp.PreventivePlan, result.IncidentReport!.FollowUp);
        Assert.Contains(CaseAction.WriteIncidentReport, result.AllowedActions); // may be rewritten
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task IncidentReport_Customer_IsNotShown()
    {
        var id = await EmergencyAtAsync(CaseStatus.Closed);
        await Sut.WriteIncidentReportAsync(id, new IncidentReportRequest(
            "Corridor floor wet for an hour", "Old pipe joints in restrooms", IncidentFollowUp.PreventivePlan), default);
        As(Customer);

        var result = await Sut.GetAsync(id, default);

        Assert.Null(result.IncidentReport); // 03/12: for the building's people only
        As(Manager);
        Assert.NotNull((await Sut.GetAsync(id, default)).IncidentReport);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task IncidentReport_WrittenTwice_IsOneReportWithTheLastText()
    {
        var id = await EmergencyAtAsync(CaseStatus.Closed);
        await Sut.WriteIncidentReportAsync(id, new IncidentReportRequest(
            "Corridor floor wet for an hour", "Old pipe joints in restrooms", IncidentFollowUp.PreventivePlan), default);
        Clock.Now = Clock.Now.AddHours(2);
        As(_backup);

        var result = await Sut.WriteIncidentReportAsync(id, new IncidentReportRequest(
            "Corridor floor and one office wet", "Old pipe joints in restrooms", IncidentFollowUp.ReplacementReview), default);

        Assert.Equal(new IncidentReportResponse(
            "Corridor floor and one office wet", "Old pipe joints in restrooms", IncidentFollowUp.ReplacementReview, Clock.Now), result.IncidentReport);
        var report = Assert.Single(Db.IncidentReports.Where(r => r.CaseId == id).ToList());
        Assert.Equal(_backup.Id, report.ReportedById); // who wrote it last
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task IncidentReport_NormalCase_IsNotAllowed()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);

        Assert.Equal("case.invalid_transition", await ErrorCodeAsync(() => Sut.WriteIncidentReportAsync(id,
            new IncidentReportRequest("Nothing much happened", "Nothing to learn here", IncidentFollowUp.None), default)));
    }
}
