using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SmartMaint.Api.Common.Errors;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Audit.Dtos;
using SmartMaint.Api.Modules.PriorityLevels;
using SmartMaint.Api.Modules.PriorityLevels.Dtos;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Core;

/// <summary>ADM-08 (audit log reading) and ADM-07 (SLA hours).</summary>
public sealed class AuditAndSlaTests : IDisposable
{
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero));
    private readonly FakeCurrentUser _me = new();
    private readonly AppDbContext _db;
    private readonly AuditService _audit;
    private readonly PriorityLevelService _levels;
    private readonly PriorityLevel _normal;

    public AuditAndSlaTests()
    {
        _db = TestDbContextFactory.Create(_clock);
        var admin = new Admin("root", "Root Admin", "hash", false);
        _normal = new PriorityLevel { Code = CasePriority.Normal, Name = "Normal", SlaHours = 24 };
        _db.AddRange(admin, _normal);
        _db.SaveChanges();
        _me.Id = admin.Id;
        _me.Role = UserRole.Admin;
        _audit = new AuditService(_db, _me, _clock);
        _levels = new PriorityLevelService(_db, _audit);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task UpdateSla_ChangesTheHoursAndAuditsOldAndNew()
    {
        var result = await _levels.UpdateSlaAsync(_normal.Id, new UpdateSlaRequest(12), default);

        Assert.Equal(12, result.SlaHours);
        var row = Assert.Single(_db.AuditLogs);
        Assert.Equal(AuditTarget.PriorityLevel, row.TargetType);
        Assert.Contains("\"slaHours\":24", row.OldValue);
        Assert.Contains("\"slaHours\":12", row.NewValue);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdateSla_UnknownLevel_Throws()
    {
        var error = await Assert.ThrowsAsync<AppException>(() => _levels.UpdateSlaAsync(9999, new UpdateSlaRequest(12), default));

        Assert.Equal("priority_level.not_found", error.Code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task ListAudit_FilteredByOperation_ReturnsOnlyThoseRows()
    {
        _audit.Record(AuditTarget.Account, 1, AuditOperation.Create, null, new { Id = 1 });
        _audit.Record(AuditTarget.Account, 1, AuditOperation.Deactivate, null, new { Id = 1 });
        await _db.SaveChangesAsync();

        var page = await _audit.ListAsync(new AuditLogQuery { Operation = AuditOperation.Deactivate }, default);

        Assert.Equal(AuditOperation.Deactivate, Assert.Single(page.Items).Operation);
        Assert.Equal("Root Admin", page.Items[0].ActorName);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task ListAudit_FilteredByRole_ReturnsThatRolesActionsWithTheActor()
    {
        // 01/12 (decision 20): every role is audited.
        var tech = new Technician("tech", "Tech One", "hash", false);
        _db.Add(tech);
        await _db.SaveChangesAsync();
        _audit.Record(AuditTarget.Account, 1, AuditOperation.Create, null, new { Id = 1 });
        _audit.Record(tech.Id, AuditTarget.Case, 1, AuditOperation.Action, null, new { Action = "Accept" });
        await _db.SaveChangesAsync();

        var page = await _audit.ListAsync(new AuditLogQuery { Role = UserRole.Technician }, default);

        var row = Assert.Single(page.Items);
        Assert.Equal(tech.Id, row.ActorId);
        Assert.Equal("Tech One", row.ActorName);
        Assert.Equal(UserRole.Technician, row.ActorRole);
        Assert.Equal(AuditTarget.Case, row.TargetType);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task ListAudit_FilteredByARoleWithoutActions_IsEmpty()
    {
        _audit.Record(AuditTarget.Account, 1, AuditOperation.Create, null, new { Id = 1 });
        await _db.SaveChangesAsync();

        Assert.Empty((await _audit.ListAsync(new AuditLogQuery { Role = UserRole.Customer }, default)).Items);
        Assert.Equal(_me.Id, Assert.Single((await _audit.ListAsync(new AuditLogQuery { Role = UserRole.Admin }, default)).Items).ActorId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Record_WithNobodySignedIn_WritesNothing()
    {
        // Background jobs (SLA reminders, work order generation) have no user.
        _me.IsAuthenticated = false;

        _audit.Record(AuditTarget.Case, 1, AuditOperation.Action, null, new { Action = "Remind" });
        await _db.SaveChangesAsync();

        Assert.Empty(_db.AuditLogs);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task ListAudit_OldestFirst_ReversesTheOrder()
    {
        _audit.Record(AuditTarget.Account, 1, AuditOperation.Create, null, null);
        await _db.SaveChangesAsync();
        _clock.Now = _clock.Now.AddMinutes(5);
        _audit.Record(AuditTarget.Account, 1, AuditOperation.Deactivate, null, null);
        await _db.SaveChangesAsync();

        var page = await _audit.ListAsync(new AuditLogQuery { OldestFirst = true }, default);

        Assert.Equal([AuditOperation.Create, AuditOperation.Deactivate], page.Items.Select(i => i.Operation));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task ListAudit_ToDate_IncludesTheWholeLastDay()
    {
        _clock.Now = new DateTimeOffset(2026, 11, 2, 23, 59, 59, TimeSpan.Zero);
        _audit.Record(AuditTarget.Account, 1, AuditOperation.Update, null, null);
        await _db.SaveChangesAsync();

        var sameDay = await _audit.ListAsync(new AuditLogQuery { To = new DateOnly(2026, 11, 2) }, default);
        var dayBefore = await _audit.ListAsync(new AuditLogQuery { To = new DateOnly(2026, 11, 1) }, default);

        Assert.Equal(1, sameDay.TotalCount);
        Assert.Equal(0, dayBefore.TotalCount);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task UpdateSla_AuditRow_NamesTheLevel()
    {
        var level = _db.PriorityLevels.First();

        await _levels.UpdateSlaAsync(level.Id, new UpdateSlaRequest(12), default);

        var row = Assert.Single((await _audit.ListAsync(new AuditLogQuery { TargetType = AuditTarget.PriorityLevel }, default)).Items);
        Assert.Equal(level.Id, row.TargetId);
    }

    // ----- two saves at the same moment -----

    [Theory]
    [Trait(TestType.Key, TestType.Abnormal)]
    [InlineData(PostgresErrorCodes.UniqueViolation, 409)]
    [InlineData(PostgresErrorCodes.NotNullViolation, 500)]
    public async Task ExceptionHandler_UniqueIndexHit_Answers409_OtherDatabaseErrorsStay500(string sqlState, int status)
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        var error = new DbUpdateException("save failed", new PostgresException("refused", "ERROR", "ERROR", sqlState));

        await new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance).TryHandleAsync(context, error, default);

        Assert.Equal(status, context.Response.StatusCode);
    }

    // ----- Council 21/12: a more urgent level never gets more time -----

    private async Task AddLevelsAsync()
    {
        _db.AddRange(
            new PriorityLevel { Code = CasePriority.Emergency, Name = "Emergency", SlaHours = 4 },
            new PriorityLevel { Code = CasePriority.High, Name = "High", SlaHours = 8 },
            new PriorityLevel { Code = CasePriority.Low, Name = "Low", SlaHours = 72 });
        await _db.SaveChangesAsync();
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdateSla_MoreTimeThanALessUrgentLevel_Throws()
    {
        await AddLevelsAsync();

        var error = await Assert.ThrowsAsync<AppException>(() => _levels.UpdateSlaAsync(_normal.Id, new UpdateSlaRequest(100), default));

        Assert.Equal("priority_level.out_of_order", error.Code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UpdateSla_LessTimeThanAMoreUrgentLevel_Throws()
    {
        await AddLevelsAsync();

        var error = await Assert.ThrowsAsync<AppException>(() => _levels.UpdateSlaAsync(_normal.Id, new UpdateSlaRequest(6), default));

        Assert.Equal("priority_level.out_of_order", error.Code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task UpdateSla_EqualToTheNeighbours_IsAccepted()
    {
        await AddLevelsAsync();

        Assert.Equal(8, (await _levels.UpdateSlaAsync(_normal.Id, new UpdateSlaRequest(8), default)).SlaHours);
        Assert.Equal(72, (await _levels.UpdateSlaAsync(_normal.Id, new UpdateSlaRequest(72), default)).SlaHours);
    }
}
