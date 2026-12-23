using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Assets;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Catalog;
using SmartMaint.Api.Modules.Notifications;

namespace SmartMaint.Api.Modules.Maintenance;

/// <summary>
/// Council 21/12 (comment 6): when a manager approves a setup request, each new asset joins the plans of its building
/// (all but archived ones) that already service its type and have "auto-add new assets" on, so the staff do not add it by hand. Only
/// assets tracked one by one (a lot is repaired on a case, never on a plan). The plan keeps its approval: the row
/// follows the rules the staff already agreed (same trigger, same checklist, same rhythm).
/// </summary>
public interface IPlanAutoAdd
{
    /// <summary>
    /// Adds the rows (saved by the caller's SaveChanges, like notifications) and returns the plans that got any.
    /// </summary>
    Task<IReadOnlyList<long>> AddNewAssetsAsync(IReadOnlyCollection<long> assetIds, CancellationToken cancellationToken);

    /// <summary>After the save: makes the work orders already within their lead time (like approving a plan).</summary>
    Task MakeDueWorkOrdersAsync(IReadOnlyList<long> planIds, CancellationToken cancellationToken);
}

internal sealed class PlanAutoAdd(
    AppDbContext db,
    INotificationService notifications,
    IAuditService audit,
    IMaintenanceGenerator generator,
    TimeProvider clock) : IPlanAutoAdd
{
    public async Task<IReadOnlyList<long>> AddNewAssetsAsync(
        IReadOnlyCollection<long> assetIds, CancellationToken cancellationToken)
    {
        if (assetIds.Count == 0)
        {
            return [];
        }

        var assets = await db.Assets.AsNoTracking()
            .Where(a => assetIds.Contains(a.Id) && a.RetiredAt == null && a.Type.Tracking == AssetTracking.Item)
            .OrderBy(a => a.Id)
            .Select(a => new NewAsset(a.Id, a.TypeId, a.InstallDate, a.Room.Floor.BuildingId))
            .ToListAsync(cancellationToken);
        if (assets.Count == 0)
        {
            return [];
        }

        var typeIds = assets.Select(a => a.TypeId).Distinct().ToList();
        var plans = await db.MaintenanceTriggers
            // Also a paused plan or one waiting for (re-)approval: the asset is serviced once it runs. Skipping them would
            // leave the asset out for good, nothing looks for it later.
            .Where(p => p.Status != TriggerStatus.Archived && p.AutoAddAssets && p.Details.Any(d => typeIds.Contains(d.AssetTypeId)))
            .Include(p => p.Details).ThenInclude(d => d.Assets).ThenInclude(a => a.Technician)
            .Include(p => p.Details).ThenInclude(d => d.Assets).ThenInclude(a => a.Asset).ThenInclude(a => a.Room)
            .ThenInclude(r => r.Floor)
            .AsSplitQuery()
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken);

        var trades = await TradesAsync(assets, cancellationToken);
        var load = await LoadAsync(cancellationToken);
        var today = MaintenanceSchedule.Today(clock);
        var changed = new List<long>();
        foreach (var plan in plans)
        {
            // The building of a plan is the building of its assets (the ERD has no building column on plans).
            var buildingId = plan.Details.SelectMany(d => d.Assets).Select(a => (long?)a.Asset.Room.Floor.BuildingId)
                .FirstOrDefault();
            var added = new List<string>();
            foreach (var asset in assets.Where(a => a.BuildingId == buildingId))
            {
                if (TryAdd(plan, asset, today, d => Choose(trades[asset.TypeId], load) ?? TechnicianOf(d)) is { } first)
                {
                    var code = Asset.CodeOf(asset.Id);
                    added.Add(code);
                    audit.Record(AuditTarget.MaintenancePlan, plan.Id, AuditOperation.Update, null,
                        new { plan.Id, plan.Name, Action = "auto add asset", Asset = code, FirstDue = first });
                }
            }

            if (added.Count > 0)
            {
                notifications.Send([plan.StaffId], $"{string.Join(", ", added)} added to plan \"{plan.Name}\".");
                db.Touch(plan); // a manager or staff member with the plan open sees the new row before saving
                changed.Add(plan.Id);
            }
        }

        return changed;
    }

    public async Task MakeDueWorkOrdersAsync(IReadOnlyList<long> planIds, CancellationToken cancellationToken)
    {
        foreach (var id in planIds)
        {
            await generator.RunForPlanAsync(id, cancellationToken);
        }
    }

    /// <summary>
    /// Adds the asset to the plan's trigger of its type and returns its first due day, or null when it does not fit: no
    /// trigger of that type, already in the plan (one asset, one trigger) or the rows end before its first due day.
    /// </summary>
    private static DateOnly? TryAdd(
        MaintenanceTrigger plan, NewAsset asset, DateOnly today, Func<MaintenanceWorkOrderDetail, long?> technician)
    {
        var trigger = plan.Details.Where(d => d.AssetTypeId == asset.TypeId).OrderBy(d => d.Id).FirstOrDefault();
        if (trigger is null || plan.Details.Any(d => d.Assets.Any(a => a.AssetId == asset.Id)))
        {
            return null;
        }

        // Never in the past, never before the plan starts.
        var notBefore = plan.StartDate > today ? plan.StartDate : today;
        var first = MaintenanceSchedule.FirstDueFrom(asset.InstallDate ?? today, trigger, notBefore);
        var end = EndOf(plan, trigger);
        if (end is { } last && first > last)
        {
            return null;
        }

        trigger.Assets.Add(new MaintenanceWorkOrderAsset
        {
            AssetId = asset.Id,
            StartTime = first,
            EndTime = end,
            TechnicianId = technician(trigger),
            AutoAdded = true,
        });
        return first;
    }

    /// <summary>The rows of a trigger usually end with the plan: the new row ends with the latest of them.</summary>
    private static DateOnly? EndOf(MaintenanceTrigger plan, MaintenanceWorkOrderDetail trigger)
    {
        var rows = trigger.Assets.Where(a => !a.Asset.IsRetired).ToList();
        if (rows.Count == 0 || rows.Any(a => a.EndTime is null))
        {
            return plan.EndDate;
        }

        var end = rows.Max(a => a.EndTime!.Value);
        return plan.EndDate is { } planEnd && planEnd < end ? planEnd : end;
    }

    /// <summary>Team note 23/12: the active technicians whose specialty fits each new asset's type.</summary>
    private async Task<Dictionary<long, List<long>>> TradesAsync(IReadOnlyList<NewAsset> assets, CancellationToken cancellationToken)
    {
        var typeIds = assets.Select(a => a.TypeId).Distinct().ToList();
        var types = await db.AssetTypes.AsNoTracking().Where(t => typeIds.Contains(t.Id))
            .Select(t => new { t.Id, t.Name, t.Category.CategoryName, t.Category.Code }).ToListAsync(cancellationToken);
        var technicians = await db.Technicians.AsNoTracking().Where(t => t.Status == UserStatus.Active)
            .Select(t => new { t.Id, Specialties = t.Specialties.Select(s => s.Specialty.Name).ToList() })
            .ToListAsync(cancellationToken);
        return types.ToDictionary(t => t.Id, t =>
        {
            var work = TechnicianOptions.Words($"{t.Name} {t.CategoryName} {t.Code}").ToHashSet();
            return technicians.Where(x => TechnicianOptions.Fits(x.Specialties, work)).Select(x => x.Id).ToList();
        });
    }

    /// <summary>How much each technician has: the open cases, and the assets he services on running plans.</summary>
    private async Task<Dictionary<long, int>> LoadAsync(CancellationToken cancellationToken)
    {
        var cases = await db.Cases.AsNoTracking()
            .Where(c => c.AssignedTechnicianId != null && !AssetService.FinishedStatuses.Contains(c.Status) && c.Status != CaseStatus.Completed)
            .Select(c => c.AssignedTechnicianId!.Value).ToListAsync(cancellationToken);
        var rows = await db.MaintenanceWorkOrderAssets.AsNoTracking()
            .Where(a => a.TechnicianId != null && a.Asset.RetiredAt == null && a.WorkOrderDetail.Trigger.Status != TriggerStatus.Archived)
            .Select(a => a.TechnicianId!.Value).ToListAsync(cancellationToken);
        return cases.Concat(rows).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
    }

    /// <summary>The least busy of them, at random when several are; the pick counts at once, so a batch is shared out.</summary>
    private static long? Choose(IReadOnlyList<long> technicians, Dictionary<long, int> load)
    {
        if (technicians.Count == 0) return null;
        var least = technicians.Min(id => load.GetValueOrDefault(id));
        var free = technicians.Where(id => load.GetValueOrDefault(id) == least).ToList();
        var chosen = free[Random.Shared.Next(free.Count)];
        load[chosen] = least + 1;
        return chosen;
    }

    /// <summary>
    /// Nobody has the specialty: the active technician used most by the trigger's rows (fewest id on a tie); none = the
    /// staff assigns.
    /// </summary>
    private static long? TechnicianOf(MaintenanceWorkOrderDetail trigger) =>
        trigger.Assets
            .Where(a => a.Technician is { Status: UserStatus.Active })
            .GroupBy(a => a.TechnicianId!.Value)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => (long?)g.Key)
            .FirstOrDefault();

    private sealed record NewAsset(long Id, long TypeId, DateOnly? InstallDate, long BuildingId);
}
