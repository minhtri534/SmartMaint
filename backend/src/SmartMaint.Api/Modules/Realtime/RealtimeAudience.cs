using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.AssetChanges;

namespace SmartMaint.Api.Modules.Realtime;

/// <summary>A case that changed and the users who can see it.</summary>
public sealed record CaseAudience(long Id, string Code, CaseStatus Status, IReadOnlySet<long> UserIds);

/// <summary>A change list that changed and the users who can see it.</summary>
public sealed record ChangeListAudience(long Id, AssetChangeListStatus Status, IReadOnlySet<long> UserIds);

/// <summary>
/// Who is told about a change: exactly the users the API would show it to (B3), so the socket never tells anyone
/// about a case they cannot open. Keep in step with <c>CaseService.Visible</c> and the change-list rules.
/// </summary>
public sealed class RealtimeAudience(AppDbContext db)
{
    /// <summary>
    /// A case is seen by its customer and the customers who follow it, the technician on it, and the
    /// staff and managers of its building.
    /// </summary>
    public async Task<IReadOnlyList<CaseAudience>> ForCasesAsync(IReadOnlyCollection<long> caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Count == 0) return [];
        var rows = await db.Cases.AsNoTracking()
            .Where(c => caseIds.Contains(c.Id))
            .Select(c => new
            {
                c.Id,
                c.Status,
                c.RequestingCustomerId,
                c.AssignedTechnicianId,
                c.Room.Floor.BuildingId,
                Followers = c.Followers.Select(f => f.CustomerId).ToList(),
            })
            .ToListAsync(cancellationToken);

        var buildingIds = rows.Select(r => r.BuildingId).Distinct().ToList();
        var staff = await db.StaffBuildingAssignments.AsNoTracking()
            .Where(a => buildingIds.Contains(a.BuildingId))
            .Select(a => new { a.BuildingId, UserId = a.StaffId })
            .ToListAsync(cancellationToken);
        var managers = await db.ManagerBuildingAssignments.AsNoTracking()
            .Where(a => buildingIds.Contains(a.BuildingId))
            .Select(a => new { a.BuildingId, UserId = a.ManagerId })
            .ToListAsync(cancellationToken);

        return rows.Select(r =>
        {
            var users = new HashSet<long>(r.Followers);
            if (r.RequestingCustomerId is { } customer) users.Add(customer);
            if (r.AssignedTechnicianId is { } technician) users.Add(technician);
            users.UnionWith(staff.Where(s => s.BuildingId == r.BuildingId).Select(s => s.UserId));
            users.UnionWith(managers.Where(m => m.BuildingId == r.BuildingId).Select(m => m.UserId));
            return new CaseAudience(r.Id, Case.CodeOf(r.Id), r.Status, users);
        }).ToList();
    }

    /// <summary>
    /// A change list is seen by the staff member who wrote it; once sent (not a draft) also by the managers of the
    /// buildings it touches, or every manager for a list that touches no existing building (it only adds new ones). When
    /// the writer lost a building of it, also by the staff who may take it over.
    /// </summary>
    public async Task<IReadOnlyList<ChangeListAudience>> ForChangeListsAsync(
        IReadOnlyCollection<long> listIds, CancellationToken cancellationToken)
    {
        if (listIds.Count == 0) return [];
        var lists = await db.AssetChangeLists.AsNoTracking()
            .Include(l => l.Items)
            .Where(l => listIds.Contains(l.Id))
            .ToListAsync(cancellationToken);

        var result = new List<ChangeListAudience>();
        foreach (var list in lists)
        {
            var users = new HashSet<long> { list.StaffId };
            var touched = await AssetChangeBuildings.TouchedAsync(db, list, cancellationToken);
            users.UnionWith(await AssetChangeBuildings.TakeOverStaffAsync(db, list, touched, cancellationToken));
            if (list.Status != AssetChangeListStatus.Draft)
            {
                users.UnionWith(touched.Count == 0
                    ? await db.Managers.AsNoTracking().Where(m => m.Status == UserStatus.Active).Select(m => m.Id).ToListAsync(cancellationToken)
                    : await db.ManagerBuildingAssignments.AsNoTracking().Where(a => touched.Contains(a.BuildingId))
                        .Select(a => a.ManagerId).ToListAsync(cancellationToken));
            }

            result.Add(new ChangeListAudience(list.Id, list.Status, users));
        }

        return result;
    }
}
