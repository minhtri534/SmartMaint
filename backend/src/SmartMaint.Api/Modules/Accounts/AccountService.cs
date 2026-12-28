using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Accounts.Dtos;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Audit.Dtos;
using SmartMaint.Api.Modules.Notifications;
using SmartMaint.Api.Modules.Schedule;
using Microsoft.Extensions.Options;

namespace SmartMaint.Api.Modules.Accounts;

internal sealed class AccountService(
    AppDbContext db,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    IAuditService audit,
    IEmailSender email,
    IOptions<EmailOptions> emailOptions,
    TimeProvider clock) : IAccountService
{
    // ----- reads ------------------------------------------------------------------------------------------------

    public async Task<AdminOverviewResponse> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var counts = await db.Accounts.AsNoTracking()
            .GroupBy(a => new { a.Role, a.Status })
            .Select(g => new { g.Key.Role, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var byRole = Enum.GetValues<UserRole>()
            .Select(role => new RoleCountResponse(
                role,
                counts.Where(c => c.Role == role && c.Status == UserStatus.Active).Sum(c => c.Count),
                counts.Where(c => c.Role == role && c.Status == UserStatus.Deactivated).Sum(c => c.Count)))
            .ToList();

        var lockedNow = await db.Accounts.CountAsync(a => a.LockedUntil != null && a.LockedUntil > now, cancellationToken);
        var mustChange = await db.Accounts.CountAsync(
            a => a.MustChangePassword && a.Status == UserStatus.Active, cancellationToken);
        var recent = await audit.ListAsync(new AuditLogQuery { PageSize = 5 }, cancellationToken);

        return new AdminOverviewResponse(byRole, lockedNow, mustChange, recent.Items);
    }

    public async Task<PagedResult<AccountSummaryResponse>> ListAsync(AccountListQuery query, CancellationToken cancellationToken)
    {
        var rows = db.Accounts.AsNoTracking();
        if (query.Role is { } role)
        {
            rows = rows.Where(a => a.Role == role);
        }

        if (query.Status is { } status)
        {
            rows = rows.Where(a => a.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            rows = rows.Where(a =>
                a.Username.Contains(term) || a.FullName.ToLower().Contains(term) || a.Email.Contains(term)
                || (a.PhoneNumber != null && a.PhoneNumber.Contains(term)));
        }

        var now = clock.GetUtcNow();
        var total = await rows.CountAsync(cancellationToken);
        var sorted = query.LastSignIn?.ToLowerInvariant() switch
        {
            "desc" => rows.OrderBy(a => a.LastLoginAt == null).ThenByDescending(a => a.LastLoginAt),
            "asc" => rows.OrderBy(a => a.LastLoginAt == null).ThenBy(a => a.LastLoginAt),
            _ => rows.OrderBy(a => a.Role),
        };
        var items = await sorted.ThenBy(a => a.FullName).ThenBy(a => a.Id)
            .Skip(query.Skip).Take(query.PageSize)
            .Select(a => new AccountSummaryResponse(
                a.Id, a.Username, a.FullName, a.Email, a.PhoneNumber, a.Role, a.Status,
                a.LockedUntil != null && a.LockedUntil > now, a.LastLoginAt, a.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AccountSummaryResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task<AccountDetailResponse> GetAsync(long id, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw AccountErrors.NotFound();
        return await ToDetailAsync(account, cancellationToken);
    }

    // ----- create / edit ----------------------------------------------------------------------------------------

    public async Task<AccountWithPasswordResponse> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        await EnsureEmailFreeAsync(email, exceptId: null, cancellationToken);
        var phone = NormalizePhone(request.PhoneNumber);
        await EnsurePhoneFreeAsync(phone, exceptId: null, cancellationToken);

        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var temporaryPassword = TemporaryPassword.Generate();
        var account = Account.New(
            request.Role, await NewUsernameAsync(email, cancellationToken), request.FullName,
            passwordHasher.Hash(temporaryPassword), mustChangePassword: true);
        account.Email = email;
        account.PhoneNumber = phone;
        db.Accounts.Add(account);
        var othersBefore = await OtherStaffAsync(account, request, cancellationToken);
        await ApplyRoleDetailsAsync(account, request, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        audit.Record(AuditTarget.Account, account.Id, AuditOperation.Create, null, await SnapshotAsync(account.Id, cancellationToken));
        await RecordReplacedStaffAsync(othersBefore, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);

        // The e-mail is the check that the address is right: signing in with this password proves it (Leader 24/11).
        var sent = await SendPasswordAsync(account, temporaryPassword, isNew: true, cancellationToken);
        return new AccountWithPasswordResponse(await GetAsync(account.Id, cancellationToken), sent, sent ? null : temporaryPassword);
    }

    public async Task<AccountDetailResponse> UpdateAsync(long id, UpdateAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await FindAsync(id, cancellationToken);
        await EnsureAllowedAsync(account, AccountAction.Edit, cancellationToken);

        var email = NormalizeEmail(request.Email);
        await EnsureEmailFreeAsync(email, exceptId: id, cancellationToken);
        var phone = NormalizePhone(request.PhoneNumber);
        await EnsurePhoneFreeAsync(phone, exceptId: id, cancellationToken);

        var before = await SnapshotAsync(id, cancellationToken);
        var othersBefore = await OtherStaffAsync(account, request, cancellationToken);
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        account.FullName = request.FullName.Trim();
        account.Email = email;
        account.PhoneNumber = phone;
        await ApplyRoleDetailsAsync(account, request, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        audit.Record(AuditTarget.Account, id, AuditOperation.Update, before, await SnapshotAsync(id, cancellationToken));
        await RecordReplacedStaffAsync(othersBefore, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<IReadOnlyList<BuildingStaffResponse>> GetBuildingStaffAsync(CancellationToken cancellationToken)
    {
        var rows = await db.StaffBuildingAssignments.AsNoTracking()
            .Select(a => new { a.BuildingId, a.IsPrimary, a.StaffId, a.Staff.FullName })
            .ToListAsync(cancellationToken);
        var buildings = await db.Buildings.AsNoTracking().Where(b => b.DeletedAt == null).OrderBy(b => b.Name)
            .Select(b => new { b.Id, b.Name }).ToListAsync(cancellationToken);
        return buildings.Select(b =>
        {
            var primary = rows.FirstOrDefault(r => r.BuildingId == b.Id && r.IsPrimary);
            var backup = rows.FirstOrDefault(r => r.BuildingId == b.Id && !r.IsPrimary);
            return new BuildingStaffResponse(b.Id, b.Name,
                primary is null ? null : new StaffRef(primary.StaffId, primary.FullName),
                backup is null ? null : new StaffRef(backup.StaffId, backup.FullName));
        }).ToList();
    }

    // ----- DLG-16 actions ---------------------------------------------------------------------------------------

    public Task<AccountDetailResponse> DeactivateAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, AccountAction.Deactivate, AuditOperation.Deactivate, async account =>
        {
            await EnsureCanLeaveAsync(account, cancellationToken);

            // a backup leaves the building with the account: an inactive account handles nothing
            db.StaffBuildingAssignments.RemoveRange(
                await db.StaffBuildingAssignments.Where(a => a.StaffId == id).ToListAsync(cancellationToken));

            account.Status = UserStatus.Deactivated;
        }, cancellationToken);

    public Task<AccountDetailResponse> ReactivateAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, AccountAction.Reactivate, AuditOperation.Reactivate, account =>
        {
            account.Status = UserStatus.Active;
            return Task.CompletedTask;
        }, cancellationToken);

    public async Task<TemporaryPasswordResponse> ResetPasswordAsync(long id, CancellationToken cancellationToken)
    {
        var temporaryPassword = TemporaryPassword.Generate();
        await ActAsync(id, AccountAction.ResetPassword, AuditOperation.ResetPassword, account =>
        {
            account.ResetPassword(passwordHasher.Hash(temporaryPassword));
            return Task.CompletedTask;
        }, cancellationToken);
        var sent = await SendPasswordAsync(await FindAsync(id, cancellationToken), temporaryPassword, isNew: false, cancellationToken);
        return new TemporaryPasswordResponse(sent, sent ? null : temporaryPassword);
    }

    public Task<AccountDetailResponse> UnlockAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, AccountAction.Unlock, AuditOperation.Unlock, account =>
        {
            account.Unlock();
            return Task.CompletedTask;
        }, cancellationToken);

    public async Task DeleteAsync(long id, CancellationToken cancellationToken)
    {
        var account = await FindAsync(id, cancellationToken);
        await EnsureAllowedAsync(account, AccountAction.Delete, cancellationToken);
        await EnsureCanLeaveAsync(account, cancellationToken);
        var before = await SnapshotAsync(id, cancellationToken);

        // Its settings go with it: specialties, buildings, the notifications it received.
        db.TechnicianSpecialties.RemoveRange(db.TechnicianSpecialties.Where(t => t.TechnicianId == id));
        db.StaffBuildingAssignments.RemoveRange(db.StaffBuildingAssignments.Where(a => a.StaffId == id));
        db.ManagerBuildingAssignments.RemoveRange(db.ManagerBuildingAssignments.Where(a => a.ManagerId == id));
        db.Notifications.RemoveRange(db.Notifications.Where(n => n.UserId == id));
        // The only audit rows a never-used account can have (HasHistoryAsync); they point at the account.
        db.AuditLogs.RemoveRange(db.AuditLogs.Where(a => a.AccountId == id && RefusedSignIns.Contains(a.Operation)));
        db.Accounts.Remove(account);
        audit.Record(AuditTarget.Account, id, AuditOperation.Delete, before, null);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The temporary password by e-mail (meeting note 18/11). False when e-mail is not set up or the server refused:
    /// the Administrator then gets the password on screen, as before.
    /// </summary>
    private async Task<bool> SendPasswordAsync(Account account, string password, bool isNew, CancellationToken cancellationToken)
    {
        var signIn = emailOptions.Value.WebUrl is { Length: > 0 } url ? $"{url.TrimEnd('/')}/login" : "the SmartMaint sign-in page";
        var intro = isNew
            ? "An account was made for you in SmartMaint."
            : "Your SmartMaint password was reset by an administrator.";
        var body = string.Join("\n",
            $"Hello {account.FullName},",
            "",
            intro,
            "",
            $"Sign in at {signIn} with {account.Email} and this temporary password:",
            "",
            $"    {password}",
            "",
            "You will choose your own password right after signing in.",
            "If you did not expect this e-mail, tell your building's facility office.",
            "",
            "SmartMaint");
        return await email.SendAsync(
            account.Email, isNew ? "Your SmartMaint account" : "Your new SmartMaint password", body, cancellationToken);
    }

    /// <summary>Check the action, change the account, write the audit row (old / new) in the same save.</summary>
    private async Task<AccountDetailResponse> ActAsync(
        long id, AccountAction action, AuditOperation operation, Func<Account, Task> apply, CancellationToken cancellationToken)
    {
        var account = await FindAsync(id, cancellationToken);
        await EnsureAllowedAsync(account, action, cancellationToken);

        var before = await SnapshotAsync(id, cancellationToken);
        await apply(account);
        audit.Record(AuditTarget.Account, id, operation, before, Snapshot(account, before));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    // ----- rules ------------------------------------------------------------------------------------------------

    private async Task<IReadOnlyList<AccountAction>> AllowedActionsAsync(
        Account account, CancellationToken cancellationToken)
    {
        var self = account.Id == currentUser.Id;
        var active = account.Status == UserStatus.Active;
        var lastAdmin = account.Role == UserRole.Admin && active && !await db.Accounts.AnyAsync(
            a => a.Role == UserRole.Admin && a.Status == UserStatus.Active && a.Id != account.Id, cancellationToken);

        var actions = new List<AccountAction> { AccountAction.Edit };
        if (active && !self && !lastAdmin) actions.Add(AccountAction.Deactivate);
        if (!active) actions.Add(AccountAction.Reactivate);
        if (active && !self) actions.Add(AccountAction.ResetPassword);
        if (account.IsLockedOut(clock.GetUtcNow())) actions.Add(AccountAction.Unlock);
        if (!self && !lastAdmin && !await HasHistoryAsync(account.Id, cancellationToken)) actions.Add(AccountAction.Delete);
        return actions;
    }

    private async Task EnsureAllowedAsync(Account account, AccountAction action, CancellationToken cancellationToken)
    {
        if ((await AllowedActionsAsync(account, cancellationToken)).Contains(action))
        {
            return;
        }

        var lastAdmin = action == AccountAction.Deactivate && account.Role == UserRole.Admin && account.Id != currentUser.Id
                        && account.Status == UserStatus.Active;
        throw lastAdmin ? AccountErrors.LastAdmin() : AccountErrors.ActionNotAllowed();
    }

    /// <summary>
    /// Council 21/12: nobody leaves work or a building behind. The same rules for deactivating and deleting: a new account
    /// that never signed in can already be the primary, or the only manager, of a building.
    /// </summary>
    private async Task EnsureCanLeaveAsync(Account account, CancellationToken cancellationToken)
    {
        var id = account.Id;
        // The same list as the technician picker and the calendar: a case approved but not accepted yet counts too.
        var openCases = await db.Cases.CountAsync(
            c => c.AssignedTechnicianId == id && ScheduleRules.OpenStatuses.Contains(c.Status), cancellationToken);
        if (openCases > 0)
        {
            throw AccountErrors.OpenWork(openCases);
        }

        // A technician named on a running maintenance plan would still get its work orders.
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var plan = await db.MaintenanceWorkOrderAssets
            .Where(a => a.TechnicianId == id && (a.EndTime == null || a.EndTime >= today)
                        && (a.WorkOrderDetail.Trigger.Status == TriggerStatus.Active
                            || a.WorkOrderDetail.Trigger.Status == TriggerStatus.Paused
                            || a.WorkOrderDetail.Trigger.Status == TriggerStatus.PendingApproval))
            .Select(a => a.WorkOrderDetail.Trigger.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (plan is not null)
        {
            throw AccountErrors.InPlan(plan);
        }

        var primaryOf = await db.StaffBuildingAssignments
            .Where(a => a.StaffId == id && a.IsPrimary).Select(a => a.Building.Name).FirstOrDefaultAsync(cancellationToken);
        if (primaryOf is not null)
        {
            throw AccountErrors.PrimaryLeaves(primaryOf);
        }

        // A deactivated manager already manages nothing: the building loses nobody when that account is deleted.
        if (account.Status != UserStatus.Active) return;
        var managed = await db.ManagerBuildingAssignments.Where(a => a.ManagerId == id).Select(a => a.BuildingId)
            .ToListAsync(cancellationToken);
        var alone = await LastManagerOfAsync(id, managed, cancellationToken);
        if (alone is not null)
        {
            throw AccountErrors.LastManager(alone);
        }
    }

    private static readonly AuditOperation[] RefusedSignIns = [AuditOperation.SignInFailed, AuditOperation.AccountLocked];

    /// <summary>
    /// Has this account left a trace in the system?
    /// </summary>
    private async Task<bool> HasHistoryAsync(long id, CancellationToken cancellationToken) =>
        await db.CaseStatusHistory.AnyAsync(h => h.ChangedById == id, cancellationToken)
        || await db.Cases.AnyAsync(
            c => c.RequestingCustomerId == id || c.StaffId == id || c.AssignedTechnicianId == id, cancellationToken)
        || await db.TechnicianRejections.AnyAsync(r => r.TechnicianId == id, cancellationToken)
        // A refused sign-in is not something the account did: anybody can type its e-mail.
        || await db.AuditLogs.AnyAsync(a => a.AccountId == id && !RefusedSignIns.Contains(a.Operation), cancellationToken)
        // meeting note 18/11: "data" also means a cost line, a followed case, a plan, a change list or an assistant chat
        || await db.Costs.AnyAsync(c => c.AddedById == id, cancellationToken)
        || await db.CaseFollowers.AnyAsync(f => f.CustomerId == id, cancellationToken)
        || await db.CaseOutsideRequests.AnyAsync(r => r.RequestedById == id || r.HandedOverById == id, cancellationToken)
        || await db.CaseNotFixedReports.AnyAsync(r => r.AnsweredById == id, cancellationToken)
        || await db.IncidentReports.AnyAsync(r => r.ReportedById == id, cancellationToken)
        || await db.MaintenanceTriggers.AnyAsync(p => p.StaffId == id || p.ApprovingManagerId == id, cancellationToken)
        || await db.MaintenanceWorkOrderAssets.AnyAsync(a => a.TechnicianId == id, cancellationToken)
        || await db.AssetChangeLists.AnyAsync(l => l.StaffId == id || l.ReviewerId == id, cancellationToken)
        || await db.AiConversations.AnyAsync(c => c.UserId == id, cancellationToken);

    /// <summary>Technician rate + specialties, staff / manager buildings: only those of the account's role.</summary>
    private async Task ApplyRoleDetailsAsync(Account account, IRoleDetails details, CancellationToken cancellationToken)
    {
        switch (account)
        {
            case Technician technician:
                technician.HourlyRate = details.HourlyRate;
                await SetSpecialtiesAsync(technician, details.SpecialtyIds ?? [], cancellationToken);
                break;

            case Staff staff:
                await SetStaffBuildingsAsync(staff, await EnsureBuildingsAsync(details.Buildings, cancellationToken), cancellationToken);
                break;

            case Manager manager:
                await SetManagerBuildingsAsync(manager, await EnsureBuildingsAsync(details.Buildings, cancellationToken), cancellationToken);
                break;
        }
    }

    // The three Set* methods below change only what differs (remove the missing rows, add the new ones):
    // removing and re-adding the same composite key in one save is not allowed by EF.

    private async Task SetSpecialtiesAsync(Technician technician, IReadOnlyList<long> wanted, CancellationToken cancellationToken)
    {
        if (await db.Specialties.CountAsync(s => wanted.Contains(s.Id), cancellationToken) != wanted.Count)
        {
            throw AccountErrors.UnknownSpecialty();
        }

        var current = await db.TechnicianSpecialties.Where(t => t.TechnicianId == technician.Id).ToListAsync(cancellationToken);
        db.TechnicianSpecialties.RemoveRange(current.Where(t => !wanted.Contains(t.SpecialtyId)));
        foreach (var specialtyId in wanted.Where(s => current.All(t => t.SpecialtyId != s)))
        {
            db.TechnicianSpecialties.Add(new TechnicianSpecialty { Technician = technician, SpecialtyId = specialtyId });
        }
    }

    private async Task SetStaffBuildingsAsync(
        Staff staff, IReadOnlyList<BuildingAssignmentRequest> wanted, CancellationToken cancellationToken)
    {
        var current = await db.StaffBuildingAssignments.Where(a => a.StaffId == staff.Id).ToListAsync(cancellationToken);

        // An inactive account handles nothing: it cannot push the active primary or backup out of a building.
        if (staff.Status != UserStatus.Active
            && wanted.Any(w => !current.Any(a => a.BuildingId == w.BuildingId && a.IsPrimary == w.IsPrimary)))
        {
            throw AccountErrors.NotActive();
        }

        // Council 21/12: a building has one primary and at most one backup staff member. The primary cannot simply leave a
        // building: the admin chooses the new primary first (which takes the place), so the building is never left
        // without one.
        var leftAsPrimary = current
            .Where(a => a.IsPrimary && !wanted.Any(w => w.BuildingId == a.BuildingId && w.IsPrimary))
            .Select(a => a.BuildingId).ToList();
        if (leftAsPrimary.Count > 0)
        {
            var name = await db.Buildings.Where(b => leftAsPrimary.Contains(b.Id)).Select(b => b.Name).FirstAsync(cancellationToken);
            throw AccountErrors.PrimaryLeaves(name);
        }

        // Leader 25/12: a staff member is the primary of one building only (and the backup of any number of others).
        var primaryOf = wanted.Where(w => w.IsPrimary).Select(w => w.BuildingId)
            .OrderByDescending(id => current.Any(a => a.BuildingId == id && a.IsPrimary)).ToList();
        if (primaryOf.Count > 1)
        {
            var names = await db.Buildings.Where(b => primaryOf.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.Name, cancellationToken);
            throw AccountErrors.PrimaryElsewhere(names[primaryOf[0]], names[primaryOf[1]]);
        }

        db.StaffBuildingAssignments.RemoveRange(current.Where(a => wanted.All(w => w.BuildingId != a.BuildingId)));

        // Who already holds the places this staff member takes. A new primary replaces the old one, who becomes the backup
        // when that place is free (or is the one this staff member leaves), else leaves the building. A new backup
        // replaces the old backup, who leaves the building. Saved first (unique index; the caller's transaction keeps the
        // saves together).
        var buildingIds = wanted.Select(w => w.BuildingId).ToList();
        var others = await db.StaffBuildingAssignments
            .Where(a => buildingIds.Contains(a.BuildingId) && a.StaffId != staff.Id)
            .ToListAsync(cancellationToken);
        var changed = false;
        foreach (var w in wanted)
        {
            var oldPrimary = others.SingleOrDefault(a => a.BuildingId == w.BuildingId && a.IsPrimary);
            var oldBackup = others.SingleOrDefault(a => a.BuildingId == w.BuildingId && !a.IsPrimary);
            if (w.IsPrimary)
            {
                if (oldPrimary is null) continue;
                // the old primary moves to the backup place, which this staff member frees if they held it
                if (oldBackup is not null) db.StaffBuildingAssignments.Remove(oldBackup);
                oldPrimary.IsPrimary = false;
                changed = true;
            }
            else if (oldPrimary is null && !current.Any(a => a.BuildingId == w.BuildingId && !a.IsPrimary))
            {
                // Team note 23/12: a building gets its primary first; an old backup of such a building may stay.
                var name = await db.Buildings.Where(b => b.Id == w.BuildingId).Select(b => b.Name).SingleAsync(cancellationToken);
                throw AccountErrors.BackupNeedsPrimary(name);
            }
            else if (oldBackup is not null)
            {
                db.StaffBuildingAssignments.Remove(oldBackup);
                changed = true;
            }
        }

        if (changed)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        foreach (var w in wanted)
        {
            var existing = current.SingleOrDefault(a => a.BuildingId == w.BuildingId);
            if (existing is null)
            {
                db.StaffBuildingAssignments.Add(new StaffBuildingAssignment { Staff = staff, BuildingId = w.BuildingId, IsPrimary = w.IsPrimary });
            }
            else
            {
                existing.IsPrimary = w.IsPrimary;
            }
        }
    }

    private async Task SetManagerBuildingsAsync(
        Manager manager, IReadOnlyList<BuildingAssignmentRequest> wanted, CancellationToken cancellationToken)
    {
        var current = await db.ManagerBuildingAssignments.Where(a => a.ManagerId == manager.Id).ToListAsync(cancellationToken);
        var active = manager.Status == UserStatus.Active;
        if (!active && wanted.Any(w => current.All(a => a.BuildingId != w.BuildingId)))
        {
            throw AccountErrors.NotActive();
        }

        var leaving = current.Where(a => wanted.All(w => w.BuildingId != a.BuildingId)).ToList();
        // Council 21/12: a building that has a manager keeps at least one active manager (approvals stop otherwise).
        var alone = active
            ? await LastManagerOfAsync(manager.Id, leaving.Select(a => a.BuildingId).ToList(), cancellationToken)
            : null;
        if (alone is not null)
        {
            throw AccountErrors.LastManager(alone);
        }

        db.ManagerBuildingAssignments.RemoveRange(leaving);
        foreach (var w in wanted.Where(w => current.All(a => a.BuildingId != w.BuildingId)))
        {
            db.ManagerBuildingAssignments.Add(new ManagerBuildingAssignment { Manager = manager, BuildingId = w.BuildingId });
        }
    }

    /// <summary>The name of a building (of <paramref name="buildingIds"/>) that would have no active manager left.</summary>
    private async Task<string?> LastManagerOfAsync(long managerId, IReadOnlyList<long> buildingIds, CancellationToken cancellationToken)
    {
        if (buildingIds.Count == 0) return null;
        return await db.Buildings
            .Where(b => buildingIds.Contains(b.Id) && b.DeletedAt == null && !db.ManagerBuildingAssignments.Any(
                a => a.BuildingId == b.Id && a.ManagerId != managerId && a.Manager.Status == UserStatus.Active))
            .Select(b => b.Name)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<BuildingAssignmentRequest>> EnsureBuildingsAsync(
        IReadOnlyList<BuildingAssignmentRequest>? buildings, CancellationToken cancellationToken)
    {
        var list = buildings ?? [];
        var ids = list.Select(b => b.BuildingId).ToList();
        if (await db.Buildings.CountAsync(b => ids.Contains(b.Id), cancellationToken) != ids.Count)
        {
            throw AccountErrors.UnknownBuilding();
        }

        return list;
    }

    /// <summary>Null on the in-memory test database, which has no transactions.</summary>
    private async Task<IDbContextTransaction?> BeginTransactionAsync(CancellationToken cancellationToken) =>
        db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(cancellationToken) : null;

    private async Task EnsureEmailFreeAsync(string email, long? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Accounts.AnyAsync(a => a.Email == email && a.Id != exceptId, cancellationToken))
        {
            throw AccountErrors.EmailTaken();
        }
    }

    private async Task<Account> FindAsync(long id, CancellationToken cancellationToken) =>
        await db.Accounts.SingleOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw AccountErrors.NotFound();

    /// <summary>The validators made sure there is one.</summary>
    private static string NormalizeEmail(string? email) => email!.Trim().ToLowerInvariant();

    /// <summary>Stored as digits (a leading + kept), so the same number with spaces or dashes is seen as a duplicate.</summary>
    private static string? NormalizePhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : PhoneNumbers.Normalize(phone);

    /// <summary>Two accounts cannot share one phone number (meeting note 18/11; it is contact information only now).</summary>
    private async Task EnsurePhoneFreeAsync(string? phone, long? exceptId, CancellationToken cancellationToken)
    {
        if (phone is null) return;
        var others = await db.Accounts.Where(a => a.PhoneNumber != null && a.Id != exceptId)
            .Select(a => a.PhoneNumber!).ToListAsync(cancellationToken);
        if (others.Any(p => PhoneNumbers.Normalize(p) == phone)) throw AccountErrors.PhoneTaken();
    }

    /// <summary>
    /// The ERD's username column stays (unique, not null) but nobody types it any more: made from the e-mail, with a
    /// number added when taken ("lan", "lan2").
    /// </summary>
    private async Task<string> NewUsernameAsync(string email, CancellationToken cancellationToken)
    {
        var local = new string(email.Split('@')[0].ToLowerInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-').ToArray());
        var stem = local.Length >= 3 ? local[..Math.Min(local.Length, 40)] : $"user{local}";
        var candidate = stem;
        for (var n = 2; await db.Accounts.AnyAsync(a => a.Username == candidate, cancellationToken); n++)
        {
            candidate = $"{stem}{n}";
        }

        return candidate;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ----- mapping ----------------------------------------------------------------------------------------------

    private async Task<AccountDetailResponse> ToDetailAsync(Account a, CancellationToken cancellationToken)
    {
        var id = a.Id;
        var specialties = await db.TechnicianSpecialties.AsNoTracking()
            .Where(t => t.TechnicianId == id)
            .OrderBy(t => t.Specialty.Name)
            .Select(t => new SpecialtyResponse(t.SpecialtyId, t.Specialty.Name))
            .ToListAsync(cancellationToken);

        var buildings = a.Role == UserRole.Manager
            ? await db.ManagerBuildingAssignments.AsNoTracking()
                .Where(m => m.ManagerId == id)
                .Select(m => new AssignedBuildingResponse(m.BuildingId, m.Building.Name, false))
                .ToListAsync(cancellationToken)
            : await db.StaffBuildingAssignments.AsNoTracking()
                .Where(s => s.StaffId == id)
                .Select(s => new AssignedBuildingResponse(s.BuildingId, s.Building.Name, s.IsPrimary))
                .ToListAsync(cancellationToken);

        var now = clock.GetUtcNow();
        return new AccountDetailResponse(
            a.Id, a.Username, a.FullName, a.Email, a.PhoneNumber, a.Role, a.Status, a.IsLockedOut(now), a.LastLoginAt,
            a.CreatedAt, a.MustChangePassword, a.IsLockedOut(now) ? a.LockedUntil : null,
            (a as Technician)?.HourlyRate, specialties, buildings.OrderBy(b => b.BuildingName).ToList(),
            await AllowedActionsAsync(a, cancellationToken));
    }

    /// <summary>What the audit log keeps of an account (never the password hash).</summary>
    private sealed record AccountSnapshot(
        long Id,
        string Username,
        string FullName,
        string Email,
        string? PhoneNumber,
        UserRole Role,
        UserStatus Status,
        bool MustChangePassword,
        bool Locked,
        decimal? HourlyRate,
        IReadOnlyList<long> SpecialtyIds,
        IReadOnlyList<BuildingPlace> Buildings);

    /// <summary>One building of a staff member or manager; Place = "primary" / "backup" (staff only).</summary>
    private sealed record BuildingPlace(long Id, string Name, string? Place);

    private async Task<AccountSnapshot> SnapshotAsync(long id, CancellationToken cancellationToken)
    {
        var detail = await GetAsync(id, cancellationToken);
        return new AccountSnapshot(
            detail.Id, detail.Username, detail.FullName, detail.Email, detail.PhoneNumber, detail.Role, detail.Status,
            detail.MustChangePassword, detail.IsLocked, detail.HourlyRate,
            detail.Specialties.Select(s => s.Id).ToList(), detail.Buildings
                .Select(b => new BuildingPlace(
                    b.BuildingId, b.BuildingName, detail.Role != UserRole.Staff ? null : b.IsPrimary ? "primary" : "backup"))
                .ToList());
    }

    /// <summary>
    /// The other staff of the buildings this account is about to take a place in, as they are now. A new primary moves the
    /// old one to backup and may push the old backup out: that is a change of their accounts too.
    /// </summary>
    private async Task<IReadOnlyList<AccountSnapshot>> OtherStaffAsync(
        Account account, IRoleDetails details, CancellationToken cancellationToken)
    {
        if (account is not Staff) return [];
        var buildingIds = (details.Buildings ?? []).Select(b => b.BuildingId).ToList();
        var ids = await db.StaffBuildingAssignments
            .Where(a => buildingIds.Contains(a.BuildingId) && a.StaffId != account.Id)
            .Select(a => a.StaffId).Distinct().ToListAsync(cancellationToken);
        var snapshots = new List<AccountSnapshot>();
        foreach (var id in ids) snapshots.Add(await SnapshotAsync(id, cancellationToken));
        return snapshots;
    }

    /// <summary>One audit row for each of them whose place changed, so the log answers "who took me off this building?".</summary>
    private async Task RecordReplacedStaffAsync(IReadOnlyList<AccountSnapshot> before, CancellationToken cancellationToken)
    {
        foreach (var old in before)
        {
            var now = await SnapshotAsync(old.Id, cancellationToken);
            if (!now.Buildings.SequenceEqual(old.Buildings))
            {
                audit.Record(AuditTarget.Account, old.Id, AuditOperation.Update, old, now);
            }
        }
    }

    /// <summary>
    /// The snapshot after a DLG-16 action: only status, password and lock fields change, and a staff member who is
    /// deactivated leaves their buildings.
    /// </summary>
    private AccountSnapshot Snapshot(Account account, AccountSnapshot before) => before with
    {
        Status = account.Status,
        MustChangePassword = account.MustChangePassword,
        Locked = account.IsLockedOut(clock.GetUtcNow()),
        Buildings = account is Staff && account.Status == UserStatus.Deactivated ? [] : before.Buildings,
    };
}
