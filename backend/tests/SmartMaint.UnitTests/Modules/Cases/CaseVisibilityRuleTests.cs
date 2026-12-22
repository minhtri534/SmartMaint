using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>Audit 22/12: what each role may read of a case (customer, technician no longer on it, Administrator).</summary>
public sealed class CaseVisibilityRuleTests : CaseTestBase
{
    // ----- the customer and the emergency log -----

    private async Task<CaseDetailResponse> LogReadByTheCustomerAsync(EmergencyLogKind kind)
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(id, Approval(CasePriority.Emergency), default);
        var staffView = await Sut.AddLogAsync(id, new EmergencyLogRequest(kind, "Mr Nam, 0901 234 567"), default);
        Assert.Contains(staffView.History, h => h.Reason?.Contains("0901 234 567") == true);
        As(Customer);
        return await Sut.GetAsync(id, default);
    }

    [Theory]
    [InlineData(EmergencyLogKind.Workaround)]
    [InlineData(EmergencyLogKind.CustomerUpdate)]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task History_LogForTheCustomer_IsShownToThem(EmergencyLogKind kind)
    {
        var result = await LogReadByTheCustomerAsync(kind);

        Assert.Contains("0901 234 567", result.History[^1].Reason);
    }

    [Theory]
    [InlineData(EmergencyLogKind.ThirdParty)]
    [InlineData(EmergencyLogKind.Other)]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task History_InternalLog_IsNotShownToTheCustomer(EmergencyLogKind kind)
    {
        var result = await LogReadByTheCustomerAsync(kind);

        Assert.Equal(2, result.History.Count); // reported, approved
        Assert.DoesNotContain(result.History, h => h.Reason?.Contains("0901 234 567") == true);
    }

    // ----- a technician who is no longer on the case -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Decline_AfterIt_TheTechnicianNoLongerReadsTheCase()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician);

        var result = await Sut.DeclineAsync(id, new ReasonRequest("Not my specialty, please reassign"), default);

        Assert.Empty(result.AllowedActions); // the answer to the decline itself still comes back
        Assert.Equal("case.not_found", await ErrorCodeAsync(() => Sut.GetAsync(id, default)));
        Assert.Equal(0, (await Sut.ListAsync(new PageRequest(), default)).TotalCount);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Decline_ThenGivenBackToThem_TheTechnicianReadsItAgain()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Technician);
        await Sut.DeclineAsync(id, new ReasonRequest("Fully booked with another job"), default);
        As(Staff);
        await Sut.ReassignAsync(id, new ReassignRequest(Technician.Id), default);
        As(Technician);

        Assert.Equal(id, (await Sut.GetAsync(id, default)).Id);
    }

    // ----- labour costs -----

    /// <summary>Technician worked 2 h, the case was reopened and Technician2 worked 1 h.</summary>
    private async Task<long> TwoTechniciansAsync()
    {
        Technician.HourlyRate = 100_000m;
        Technician2.HourlyRate = 200_000m;
        var id = await CaseAtAsync(CaseStatus.InProgress);
        await Sut.LogHoursAsync(id, new LogHoursRequest(2), default);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        await Sut.EditAsync(id, await EditOfAsync(id) with { StatusChange = EditStatusChange.Reopen, Reason = "Still blows warm air" }, default);
        await Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id), default);
        As(Technician2);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        await Sut.LogHoursAsync(id, new LogHoursRequest(1), default);
        await Sut.CompleteAsync(id, new CompleteWorkRequest(), default);
        return id;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Costs_Staff_SeeEveryLabourLineWithoutTheHourlyRate()
    {
        var id = await TwoTechniciansAsync();
        As(Staff);

        var result = await Sut.GetAsync(id, default);

        Assert.Equal(400_000m, result.TotalCost);
        Assert.Equal(["tech: 2 h", "tech2: 1 h"], result.Costs!.Select(x => x.Description));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Costs_Technician_DoNotShowTheLabourOfTheEarlierOne()
    {
        var id = await TwoTechniciansAsync();

        var result = await Sut.GetAsync(id, default);

        Assert.Equal("tech2: 1 h", Assert.Single(result.Costs!).Description);
        Assert.Equal(200_000m, result.TotalCost);
    }

    // ----- the Administrator and the audit log (BR-11) -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Audit_CreateAndCancel_KeepTheCodeActionAndStatusOnly()
    {
        var created = await NewCaseAsync();

        await Sut.CancelAsync(created.Id, new ReasonRequest("Private: my doctor visits today"), default);

        var rows = Db.AuditLogs.Where(a => a.TargetType == AuditTarget.Case).OrderBy(a => a.Id).ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, a => Assert.Contains(created.Code, a.NewValue));
        Assert.Contains("\"status\":\"Pending\"", rows[1].OldValue);
        Assert.Contains("\"action\":\"Cancel\"", rows[1].NewValue);
        Assert.Contains("\"status\":\"Cancelled\"", rows[1].NewValue);
        Assert.DoesNotContain(rows, a => a.NewValue!.Contains(created.Title) || a.NewValue.Contains("doctor"));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Audit_EmergencyLog_DoesNotKeepItsText()
    {
        await LogReadByTheCustomerAsync(EmergencyLogKind.ThirdParty);

        Assert.DoesNotContain(Db.AuditLogs.ToList(), a => a.NewValue!.Contains("0901"));
    }
}
