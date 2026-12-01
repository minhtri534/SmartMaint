using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;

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
    /// A case is seen by its customer and the customers who follow it, the technician on it and the ones who declined
    /// it, and the staff and managers of its building.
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
                Decliners = c.Rejections.Select(r => r.TechnicianId).ToList(),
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
            var users = new HashSet<long>(r.Followers.Concat(r.Decliners));
            if (r.RequestingCustomerId is { } customer) users.Add(customer);
            if (r.AssignedTechnicianId is { } technician) users.Add(technician);
            users.UnionWith(staff.Where(s => s.BuildingId == r.BuildingId).Select(s => s.UserId));
            users.UnionWith(managers.Where(m => m.BuildingId == r.BuildingId).Select(m => m.UserId));
            return new CaseAudience(r.Id, Case.CodeOf(r.Id), r.Status, users);
        }).ToList();
    }

    /// <summary>
    /// A change list is seen by the staff member who wrote it; once sent (not a draft) also by the managers who review
    /// it: the managers of its building, or every manager for a list that spans several buildings.
    /// </summary>
    public async Task<IReadOnlyList<ChangeListAudience>> ForChangeListsAsync(
        IReadOnlyCollection<long> listIds, CancellationToken cancellationToken)
    {
        if (listIds.Count == 0) return [];
        var rows = await db.AssetChangeLists.AsNoTracking()
            .Where(l => listIds.Contains(l.Id))
            .Select(l => new { l.Id, l.Status, l.StaffId, l.BuildingId })
            .ToListAsync(cancellationToken);
        if (rows.All(r => r.Status == AssetChangeListStatus.Draft))
        {
            return rows.Select(r => new ChangeListAudience(r.Id, r.Status, new HashSet<long> { r.StaffId })).ToList();
        }

        var byBuilding = await db.ManagerBuildingAssignments.AsNoTracking()
            .Select(a => new { a.BuildingId, a.ManagerId })
            .ToListAsync(cancellationToken);
        var everyManager = await db.Managers.AsNoTracking()
            .Where(m => m.Status == UserStatus.Active)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

        return rows.Select(r =>
        {
            var users = new HashSet<long> { r.StaffId };
            if (r.Status != AssetChangeListStatus.Draft)
            {
                users.UnionWith(r.BuildingId is { } building
                    ? byBuilding.Where(a => a.BuildingId == building).Select(a => a.ManagerId)
                    : everyManager);
            }

            return new ChangeListAudience(r.Id, r.Status, users);
        }).ToList();
    }
}
