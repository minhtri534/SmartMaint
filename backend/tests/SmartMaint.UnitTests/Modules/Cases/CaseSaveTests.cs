using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Cases;

/// <summary>Audit 22/12: how a case is saved — two people at once, old forms, steps that save twice, the deadline.</summary>
public sealed class CaseSaveTests : CaseTestBase
{
    private Task<CaseDetailResponse> ReadAsync(long id)
    {
        As(Staff);
        return Sut.GetAsync(id, default);
    }

    /// <summary>Someone else saved the case after this request had read it.</summary>
    private void SavedBySomeoneElse(long id)
    {
        var entry = Db.Entry(Db.Cases.Single(x => x.Id == id));
        var version = entry.Property(x => x.Version);
        version.OriginalValue = version.CurrentValue -= 1;
        entry.State = EntityState.Unchanged;
    }

    private static AddCostRequest Part(string name = "Compressor") => new(name, null, 2_000_000m, "R-1", null);

    // ----- the version of a case --------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Detail_AfterAStepThatOnlyAddsAChildRow_HasAHigherVersion()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var before = (await ReadAsync(id)).Version;

        As(Technician);
        await Sut.AddCostAsync(id, Part(), default);

        Assert.Equal(before + 1, (await ReadAsync(id)).Version);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Edit_WithTheVersionTheFormWasOpenedWith_Works()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        var form = await EditOfAsync(id) with { Version = (await ReadAsync(id)).Version, Title = "AC in the lobby is warm" };

        Assert.Equal("AC in the lobby is warm", (await Sut.EditAsync(id, form, default)).Title);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Approve_OldForm_IsRefused()
    {
        var id = (await NewCaseAsync()).Id;
        var version = (await ReadAsync(id)).Version;
        Db.Cases.Single(c => c.Id == id).Title = "Changed meanwhile";
        await Db.SaveChangesAsync();

        Assert.Equal("data.changed", await ErrorCodeAsync(() => Sut.ApproveAsync(id, Approval() with { Version = version }, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Edit_OldForm_IsRefusedAndKeepsTheTaskAddedMeanwhile()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        var version = (await ReadAsync(id)).Version;
        var old = await EditOfAsync(id) with { Version = version };
        await Sut.EditAsync(id, old with { Tasks = [.. old.Tasks, new TaskLineRequest(null, "Check the drain", null)] }, default);

        Assert.Equal("data.changed", await ErrorCodeAsync(() => Sut.EditAsync(id, old, default)));
        Assert.Contains((await ReadAsync(id)).Tasks, t => t.Name == "Check the drain");
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Edit_OpenedBeforeADuplicateAddedATask_IsRefused()
    {
        var target = await CaseAtAsync(CaseStatus.Approved);
        var old = await EditOfAsync(target) with { Version = (await ReadAsync(target)).Version };
        var repeat = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.RejectAsync(repeat, new RejectCaseRequest(RejectReason.Duplicate, "Already reported this morning",
            new DuplicateOfRequest(target, AddAsTask: true, CopyPhotos: false, AddFollower: false)), default);

        Assert.Equal("data.changed", await ErrorCodeAsync(() => Sut.EditAsync(target, old, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Reassign_OldForm_IsRefused()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        var version = (await ReadAsync(id)).Version;
        As(Technician);
        await Sut.AcceptAsync(id, default); // now a reassign would open a new case

        As(Staff);
        Assert.Equal("data.changed", await ErrorCodeAsync(() => Sut.ReassignAsync(id, new ReassignRequest(Technician2.Id, version), default)));
        Assert.Equal(1, Db.Cases.Count());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Cancel_WhileSomeoneApprovesIt_IsRefused()
    {
        var id = (await NewCaseAsync()).Id;
        SavedBySomeoneElse(id);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => Sut.CancelAsync(id, new ReasonRequest("Not needed any more"), default));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task AddCost_OnlyAChildRowButTheCaseWasSavedMeanwhile_IsRefused()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        SavedBySomeoneElse(id);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Sut.AddCostAsync(id, Part(), default));
    }

    // ----- costs ------------------------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdateCosts_OldForm_KeepsTheLineTheTechnicianAdded()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var version = (await ReadAsync(id)).Version;
        As(Technician);
        await Sut.AddCostAsync(id, Part(), default);

        As(Staff);
        Assert.Equal("data.changed", await ErrorCodeAsync(
            () => Sut.UpdateCostsAsync(id, new UpdateCostsRequest([new CostLineRequest("Taxi", null, 50_000m)], version), default)));
        Assert.Equal("Compressor", Assert.Single((await ReadAsync(id)).Costs!).Name);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task UpdateCosts_LineLeftOut_IsRemovedAndCountedInTheAuditLog()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        As(Technician);
        await Sut.AddCostAsync(id, Part(), default);
        var version = (await ReadAsync(id)).Version;

        var result = await Sut.UpdateCostsAsync(id, new UpdateCostsRequest([], version), default);

        Assert.Empty(result.Costs!);
        Assert.Single(Db.AuditLogs, a => a.NewValue != null && a.NewValue.Contains("RemoveCostLines"));
        Assert.DoesNotContain(Db.AuditLogs, a => a.NewValue != null && a.NewValue.Contains("Compressor"));
    }

    // ----- one step, one transaction ----------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task FailedTask_RepairCaseAndItsLink_AreInTheSameSave()
    {
        var id = await CaseAtAsync(CaseStatus.InProgress);
        var c = Db.Cases.Include(x => x.Tasks).Single(x => x.Id == id);
        c.TriggerWorkOrder = new MaintenanceWorkOrderDetail { Trigger = new MaintenanceTrigger { Name = "Monthly AC" } }; // a preventive one
        await Db.SaveChangesAsync();
        var task = c.Tasks.Single();
        var linked = new List<bool>();
        Db.SavedChanges += (_, _) => linked.Add(task.RepairCaseId is not null);

        As(Technician);
        await Sut.UpdateTaskAsync(id, task.Id,
            new UpdateTaskRequest(CaseTaskStatus.Fail, "Compressor is broken", [new TaskPhotoRequest(Photo[0], null)], FailAction.CreateCase, false), default);

        Assert.True(linked[0]);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task BeginTransactionAndLock_InMemoryDatabase_DoNothing()
    {
        await using var transaction = await Db.BeginTransactionIfRelationalAsync(default);
        await Db.LockTechnicianAsync(Technician.Id, default);

        Assert.Null(transaction);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task LockTechnician_OnPostgres_TakesTheLockOfThatTechnician()
    {
        var commands = new RecordingInterceptor();
        await using var postgres = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=nowhere.invalid").AddInterceptors(commands).Options);

        await postgres.LockTechnicianAsync(42, default);

        Assert.Equal(("SELECT pg_advisory_xact_lock(@p0)", 42L), Assert.Single(commands.Sent));
    }

    /// <summary>Notes the commands instead of sending them: no connection is ever opened.</summary>
    private sealed class RecordingInterceptor : DbCommandInterceptor, IDbConnectionInterceptor
    {
        public List<(string Sql, object? Value)> Sent { get; } = [];

        public ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Sent.Add((command.CommandText, command.Parameters[0].Value));
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(-1));
        }
    }

    // ----- an emergency lowered in Edit ---------------------------------------------------------------------------

    private async Task<long> EmergencyWithoutAStartAsync()
    {
        var id = (await NewCaseAsync()).Id;
        As(Staff);
        await Sut.ApproveAsync(id, new ApproveCaseRequest(CasePriority.Emergency, Technician.Id), default);
        return id;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Edit_LoweredEmergencyWithoutAPlannedStart_IsRefused()
    {
        var id = await EmergencyWithoutAStartAsync();
        var form = await EditOfAsync(id) with { Urgency = CasePriority.Normal };

        Assert.Equal("case.planned_start_required", await ErrorCodeAsync(() => Sut.EditAsync(id, form, default)));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Edit_LoweredEmergencyWithAPlannedStart_HasAnExpectedDueTime()
    {
        var id = await EmergencyWithoutAStartAsync();
        var form = await EditOfAsync(id) with { Urgency = CasePriority.Normal, PlannedStartAt = Clock.Now.AddHours(3) };

        Assert.Equal(Clock.Now.AddHours(3 + 24), (await Sut.EditAsync(id, form, default)).ExpectedDueAt);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Edit_LoweredEmergencyAlreadyStarted_NeedsNoPlannedStart()
    {
        var id = await EmergencyWithoutAStartAsync();
        As(Technician);
        await Sut.AcceptAsync(id, default);
        await Sut.StartAsync(id, default);
        var form = await EditOfAsync(id) with { Urgency = CasePriority.Normal };

        Assert.Equal(Clock.Now.AddHours(24), (await Sut.EditAsync(id, form, default)).DueAt);
    }
}
