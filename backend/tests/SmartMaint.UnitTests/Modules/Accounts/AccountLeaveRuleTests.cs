using Microsoft.Extensions.Options;
using SmartMaint.Api.Common.Errors;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Accounts;
using SmartMaint.Api.Modules.Accounts.Dtos;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Notifications;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Accounts;

/// <summary>Who may leave (deactivate / delete), who may take a building, and what the audit log keeps of it (audit 22/12).</summary>
public sealed class AccountLeaveRuleTests : IDisposable
{
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero));
    private readonly FakeCurrentUser _me = new();
    private readonly AppDbContext _db;
    private readonly AccountService _sut;
    private readonly Building _tower = new() { Name = "Tower A" };

    public AccountLeaveRuleTests()
    {
        _db = TestDbContextFactory.Create(_clock);
        var admin = new Admin("root", "Root Admin", "hash", false);
        _db.AddRange(_tower, admin);
        _db.SaveChanges();
        _me.Id = admin.Id;
        _me.Role = UserRole.Admin;
        _sut = new AccountService(_db, _me, new PasswordHasher(), new AuditService(_db, _me, _clock), new FakeEmailSender(),
            Options.Create(new EmailOptions { WebUrl = "https://app.test" }), _clock);
    }

    public void Dispose() => _db.Dispose();

    private BuildingAssignmentRequest[] InTower(bool primary) => [new(_tower.Id, primary)];

    private async Task<long> CreateAsync(string name, UserRole role, params BuildingAssignmentRequest[] buildings) =>
        (await _sut.CreateAsync(new CreateAccountRequest(name, $"{name}@test.local", null, role, null, null, buildings), default)).Account.Id;

    private Task<AccountDetailResponse> SaveAsync(long id, string name, params BuildingAssignmentRequest[] buildings) =>
        _sut.UpdateAsync(id, new UpdateAccountRequest(name, $"{name}@test.local", null, null, null, buildings), default);

    private static async Task<string> ErrorCodeAsync(Func<Task> action) => (await Assert.ThrowsAsync<AppException>(action)).Code;

    private async Task<long> TechnicianWithCaseAsync(CaseStatus status)
    {
        var id = await CreateAsync("tech", UserRole.Technician);
        _db.Cases.Add(new Case { Title = "AC", AssignedTechnicianId = id, Status = status });
        await _db.SaveChangesAsync();
        return id;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Delete_NeverUsedAccountWithARefusedSignIn_StillWorks()
    {
        var id = await CreateAsync("typo", UserRole.Customer);
        _db.AuditLogs.AddRange(
            new AuditLog { AccountId = id, TargetType = AuditTarget.Account, TargetId = id, Operation = AuditOperation.SignInFailed },
            new AuditLog { AccountId = id, TargetType = AuditTarget.Account, TargetId = id, Operation = AuditOperation.AccountLocked });
        await _db.SaveChangesAsync();

        await _sut.DeleteAsync(id, default);

        Assert.DoesNotContain(_db.Accounts, a => a.Id == id);
        Assert.DoesNotContain(_db.AuditLogs, a => a.AccountId == id); // the foreign key would refuse the delete
    }

    // ----- a technician who still has a case (accounts-01 / R06) -----

    [Theory]
    [InlineData(CaseStatus.Approved)]
    [InlineData(CaseStatus.Accepted)]
    [InlineData(CaseStatus.OnHold)]
    [InlineData(CaseStatus.Reopened)]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Deactivate_TechnicianNamedOnAnUnfinishedCase_IsRefused(CaseStatus status)
    {
        var id = await TechnicianWithCaseAsync(status);

        Assert.Equal("account.open_work", await ErrorCodeAsync(() => _sut.DeactivateAsync(id, default)));
        Assert.Equal(UserStatus.Active, _db.Accounts.Single(a => a.Id == id).Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Deactivate_TechnicianWhoseOnlyCaseIsClosed_Works()
    {
        var id = await TechnicianWithCaseAsync(CaseStatus.Closed);

        Assert.Equal(UserStatus.Deactivated, (await _sut.DeactivateAsync(id, default)).Status);
    }

    // ----- delete follows the rules of deactivate (accounts-02) -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Delete_NeverUsedPrimary_IsRefusedAndKeepsTheBuilding()
    {
        var id = await CreateAsync("primary", UserRole.Staff, InTower(primary: true));

        Assert.Equal("account.primary_leaves", await ErrorCodeAsync(() => _sut.DeleteAsync(id, default)));
        Assert.True(Assert.Single(_db.StaffBuildingAssignments).IsPrimary);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Delete_NeverUsedOnlyManager_IsRefused()
    {
        var id = await CreateAsync("manager", UserRole.Manager, InTower(false));

        Assert.Equal("account.last_manager", await ErrorCodeAsync(() => _sut.DeleteAsync(id, default)));
        Assert.Single(_db.ManagerBuildingAssignments);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Delete_NeverUsedBackup_Works()
    {
        await CreateAsync("primary", UserRole.Staff, InTower(primary: true));
        var id = await CreateAsync("backup", UserRole.Staff, InTower(primary: false));

        await _sut.DeleteAsync(id, default);

        Assert.True(Assert.Single(_db.StaffBuildingAssignments).IsPrimary);
        Assert.DoesNotContain(_db.Accounts, a => a.Id == id);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Delete_OneOfTwoManagers_Works()
    {
        await CreateAsync("manager1", UserRole.Manager, InTower(false));
        var id = await CreateAsync("manager2", UserRole.Manager, InTower(false));

        await _sut.DeleteAsync(id, default);

        Assert.Single(_db.ManagerBuildingAssignments);
    }

    // ----- a deactivated account takes no building (accounts-03) -----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Update_DeactivatedStaffGivenABuilding_IsRefusedAndNobodyIsReplaced(bool primary)
    {
        var first = await CreateAsync("primary", UserRole.Staff, InTower(primary: true));
        var id = await CreateAsync("gone", UserRole.Staff);
        await _sut.DeactivateAsync(id, default);

        Assert.Equal("account.not_active", await ErrorCodeAsync(() => SaveAsync(id, "gone", InTower(primary))));

        var place = Assert.Single(_db.StaffBuildingAssignments);
        Assert.Equal((first, true), (place.StaffId, place.IsPrimary));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Update_DeactivatedManagerGivenABuilding_IsRefused()
    {
        var id = await CreateAsync("gone", UserRole.Manager);
        await _sut.DeactivateAsync(id, default);

        Assert.Equal("account.not_active", await ErrorCodeAsync(() => SaveAsync(id, "gone", InTower(false))));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Update_DeactivatedManagerKeepingTheSameBuilding_CanStillBeRenamed()
    {
        await CreateAsync("manager1", UserRole.Manager, InTower(false));
        var id = await CreateAsync("manager2", UserRole.Manager, InTower(false));
        await _sut.DeactivateAsync(id, default);

        var saved = await SaveAsync(id, "renamed", InTower(false));

        Assert.Equal("renamed", saved.FullName);
        Assert.Single(saved.Buildings);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Update_ReactivatedStaff_CanTakeTheBuilding()
    {
        var id = await CreateAsync("back", UserRole.Staff);
        await _sut.DeactivateAsync(id, default);
        await _sut.ReactivateAsync(id, default);

        Assert.True(Assert.Single((await SaveAsync(id, "back", InTower(true))).Buildings).IsPrimary);
    }

    // ----- the audit log says who took whose place (accounts-06) -----

    private List<AuditLog> UpdatesOf(long id) =>
        [.. _db.AuditLogs.Where(a => a.TargetId == id && a.Operation == AuditOperation.Update)];

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Update_BackupBecomesPrimary_WritesARowForBoth()
    {
        var a = await CreateAsync("anna", UserRole.Staff, InTower(primary: true));
        var b = await CreateAsync("binh", UserRole.Staff, InTower(primary: false));

        await SaveAsync(b, "binh", InTower(primary: true));

        var raised = Assert.Single(UpdatesOf(b));
        Assert.Contains("\"place\":\"backup\"", raised.OldValue);
        Assert.Contains("\"place\":\"primary\"", raised.NewValue);
        var lowered = Assert.Single(UpdatesOf(a));
        Assert.Contains("\"name\":\"Tower A\",\"place\":\"primary\"", lowered.OldValue);
        Assert.Contains("\"name\":\"Tower A\",\"place\":\"backup\"", lowered.NewValue);
        Assert.Equal(_me.Id, lowered.AccountId);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Create_NewPrimaryOfAFullBuilding_WritesRowsForTheOldPrimaryAndTheBackupWhoLeaves()
    {
        var a = await CreateAsync("anna", UserRole.Staff, InTower(primary: true));
        var b = await CreateAsync("binh", UserRole.Staff, InTower(primary: false));

        await CreateAsync("chi", UserRole.Staff, InTower(primary: true));

        Assert.Contains("\"place\":\"backup\"", Assert.Single(UpdatesOf(a)).NewValue);
        Assert.Contains("\"buildings\":[]", Assert.Single(UpdatesOf(b)).NewValue);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Update_NothingChangesForTheOther_WritesNoRowForThem()
    {
        var a = await CreateAsync("anna", UserRole.Staff, InTower(primary: true));
        var b = await CreateAsync("binh", UserRole.Staff, InTower(primary: false));

        await SaveAsync(b, "binh two", InTower(primary: false));

        Assert.Empty(UpdatesOf(a));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Deactivate_Backup_TheRowShowsTheBuildingLeft()
    {
        await CreateAsync("anna", UserRole.Staff, InTower(primary: true));
        var b = await CreateAsync("binh", UserRole.Staff, InTower(primary: false));

        await _sut.DeactivateAsync(b, default);

        var row = _db.AuditLogs.Single(a => a.Operation == AuditOperation.Deactivate);
        Assert.Contains("Tower A", row.OldValue);
        Assert.Contains("\"buildings\":[]", row.NewValue);
    }

    // ----- a building gets its primary before its backup (team note 23/12) -----

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Update_BackupOfABuildingWithoutPrimary_IsRefused()
    {
        var id = await CreateAsync("backup", UserRole.Staff);

        Assert.Equal("account.backup_needs_primary", await ErrorCodeAsync(() => SaveAsync(id, "backup", InTower(false))));

        Assert.Empty(_db.StaffBuildingAssignments);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Update_OldBackupOfABuildingWithoutPrimary_CanStillBeRenamed()
    {
        var id = await CreateAsync("backup", UserRole.Staff);
        _db.StaffBuildingAssignments.Add(new StaffBuildingAssignment { StaffId = id, BuildingId = InTower(false)[0].BuildingId });
        await _db.SaveChangesAsync();

        Assert.Equal("renamed", (await SaveAsync(id, "renamed", InTower(false))).FullName);
    }
}
