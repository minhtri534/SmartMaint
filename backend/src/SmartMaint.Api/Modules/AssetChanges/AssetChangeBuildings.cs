using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;

namespace SmartMaint.Api.Modules.AssetChanges;

/// <summary>Which buildings a change list is about. One rule for who may open it and for who hears about it live.</summary>
internal static class AssetChangeBuildings
{
    /// <summary>The existing buildings a list touches, read from its lines' targets (also after approval). Needs Items loaded.</summary>
    public static async Task<HashSet<long>> TouchedAsync(AppDbContext db, AssetChangeList list, CancellationToken cancellationToken)
    {
        var floorIds = list.Items.Where(i => i.FloorId is not null).Select(i => i.FloorId!.Value).ToList();
        var roomIds = list.Items.Where(i => i.RoomId is not null).Select(i => i.RoomId!.Value).ToList();
        var assetIds = list.Items.Where(i => i.AssetId is not null).Select(i => i.AssetId!.Value).ToList();
        var ids = list.Items.Where(i => i.BuildingId is not null && i.Kind != AssetChangeKind.AddBuilding)
            .Select(i => i.BuildingId!.Value).ToHashSet();
        ids.UnionWith(await db.Floors.Where(f => floorIds.Contains(f.Id)).Select(f => f.BuildingId).ToListAsync(cancellationToken));
        ids.UnionWith(await db.Rooms.Where(r => roomIds.Contains(r.Id)).Select(r => r.Floor.BuildingId).ToListAsync(cancellationToken));
        ids.UnionWith(await db.Assets.Where(a => assetIds.Contains(a.Id)).Select(a => a.Room.Floor.BuildingId).ToListAsync(cancellationToken));
        // A building the list added itself is not "touched" for the approval rule.
        ids.ExceptWith(list.Items.Where(i => i.Kind == AssetChangeKind.AddBuilding && i.BuildingId is not null).Select(i => i.BuildingId!.Value));
        return ids;
    }

    /// <summary>
    /// Audit 22/12: the staff who may take a list over (open, edit, take back, delete it). Nobody while its writer still
    /// looks after every building it touches; otherwise the active staff of the buildings the writer lost (a deactivated
    /// writer lost them all).
    /// </summary>
    public static async Task<HashSet<long>> TakeOverStaffAsync(
        AppDbContext db, AssetChangeList list, IReadOnlySet<long> touched, CancellationToken cancellationToken)
    {
        if (list.Status == AssetChangeListStatus.Approved || touched.Count == 0) return [];
        var kept = await db.StaffBuildingAssignments
            .Where(a => a.StaffId == list.StaffId && a.Staff.Status == UserStatus.Active)
            .Select(a => a.BuildingId).ToListAsync(cancellationToken);
        var lost = touched.Except(kept).ToList();
        if (lost.Count == 0) return [];
        return (await db.StaffBuildingAssignments
            .Where(a => lost.Contains(a.BuildingId) && a.StaffId != list.StaffId && a.Staff.Status == UserStatus.Active)
            .Select(a => a.StaffId).ToListAsync(cancellationToken)).ToHashSet();
    }
}
