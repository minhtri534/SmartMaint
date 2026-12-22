using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Notifications;

namespace SmartMaint.Api.Modules.Maintenance;

/// <summary>
/// F2 steps ⑦–⑧: for every running plan, make the work orders whose due day is within the lead time — one case per asset,
/// no customer, the checklist copied as CaseTasks, Assigned to the default technician or Approved for the staff to
/// assign (BR-06: no Pending). G3: when the work order of an earlier period or a repair of the asset is still open, or
/// it was repaired in the last 10% of the period, the staff are told so they can move or cancel the work order. Retired
/// assets are skipped.
/// The hourly job runs every plan; approving or resuming a plan runs that plan at once (Leader 09/12), so a work order
/// that is already due does not wait for the next hour.
/// </summary>
public interface IMaintenanceGenerator
{
    /// <summary>Every running plan. Returns how many work orders were made.</summary>
    Task<int> RunOnceAsync(CancellationToken cancellationToken);

    /// <summary>One plan, if it is running. Returns how many work orders were made.</summary>
    Task<int> RunForPlanAsync(long planId, CancellationToken cancellationToken);
}

internal sealed class MaintenanceGenerator(
    AppDbContext db, INotificationService notifications, TimeProvider clock, ILogger<MaintenanceGenerator>? logger = null)
    : IMaintenanceGenerator
{
    private static readonly CaseStatus[] Finished = [CaseStatus.Closed, CaseStatus.Rejected, CaseStatus.Cancelled];

    private const string PreventiveGroup = CaseCategory.PreventiveGroup;
    private const string PreventiveName = CaseCategory.PreventiveName;

    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        var ids = await db.MaintenanceTriggers
            .Where(p => p.Status == TriggerStatus.Active)
            .OrderBy(p => p.Id).Select(p => p.Id).ToListAsync(cancellationToken);
        var made = 0;
        foreach (var id in ids)
        {
            made += await RunForPlanAsync(id, cancellationToken);
        }

        return made;
    }

    /// <summary>
    /// Each plan is saved on its own: when one fails (bad data, or changed by someone at the same moment) it is logged and
    /// tried again at the next hourly run, and the other plans still get their work orders.
    /// </summary>
    public async Task<int> RunForPlanAsync(long planId, CancellationToken cancellationToken)
    {
        try
        {
            return await MakeWorkOrdersAsync(planId, cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            db.ChangeTracker.Clear(); // or the next plan's save would try the failed rows again
            logger?.LogError(e, "Maintenance plan {PlanId}: no work orders made, next try at the next run", planId);
            return 0;
        }
    }

    private async Task<int> MakeWorkOrdersAsync(long planId, CancellationToken cancellationToken)
    {
        var plan = await db.MaintenanceTriggers
            .Where(p => p.Id == planId && p.Status == TriggerStatus.Active)
            .Include(p => p.Staff)
            .Include(p => p.Details).ThenInclude(d => d.Checklist).ThenInclude(c => c.Tasks)
            .Include(p => p.Details).ThenInclude(d => d.Assets).ThenInclude(a => a.Asset).ThenInclude(a => a.Room).ThenInclude(r => r.Floor)
            .Include(p => p.Details).ThenInclude(d => d.Assets).ThenInclude(a => a.Technician)
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken);
        if (plan is null)
        {
            return 0;
        }

        var now = clock.GetUtcNow();
        var today = MaintenanceSchedule.Today(clock);
        // Before any row changes: it may save, and a due day must not be saved as done without its work order.
        var categoryId = await PreventiveCategoryIdAsync(now, cancellationToken);
        var made = new List<(Case WorkOrder, MaintenanceWorkOrderDetail Trigger, MaintenanceWorkOrderAsset Entry)>();
        foreach (var trigger in plan.Details)
        {
            foreach (var entry in trigger.Assets)
            {
                while (MaintenanceSchedule.DueToGenerate(entry, trigger, today) is { } due)
                {
                    entry.LastDueDate = due;

                    // The row may have started over (removed and added again, start day moved back): that day is done.
                    if (entry.Asset.IsRetired || await db.Cases.AnyAsync(
                            c => c.TriggerWorkOrderId == trigger.Id && c.AssetId == entry.AssetId && c.PlanDueDate == due, cancellationToken))
                    {
                        continue;
                    }

                    made.Add((NewWorkOrder(plan, trigger, entry, categoryId, due, now), trigger, entry));
                }
            }
        }

        if (made.Count == 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            return 0;
        }

        // The plan's version goes up in the same save as the work orders, so of two runs of one plan at the same moment
        // (approval during the hourly run, two servers during a deploy) the second fails as a whole. The unique index on
        // trigger, asset and due day is the safety net.
        plan.LastTriggered = now;
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        db.Cases.AddRange(made.Select(m => m.WorkOrder));
        await db.SaveChangesAsync(cancellationToken);

        // The messages carry the case codes, which exist only after the save.
        foreach (var (workOrder, trigger, entry) in made)
        {
            await NotifyAsync(workOrder, trigger, entry, now, today, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return made.Count;
    }

    private async Task NotifyAsync(
        Case workOrder, MaintenanceWorkOrderDetail trigger, MaintenanceWorkOrderAsset entry, DateTimeOffset now, DateOnly today,
        CancellationToken cancellationToken)
    {
        var text = $"{Case.CodeOf(workOrder.Id)} preventive maintenance of {entry.Asset.Name}";
        var due = $"{workOrder.PlanDueDate:yyyy-MM-dd}";
        if (workOrder.AssignedTechnicianId is { } technicianId)
        {
            notifications.Send([technicianId], $"{text} is due {due}.", workOrder.Id);
        }

        var staff = await StaffOfBuildingAsync(entry.Asset.Room.Floor.BuildingId, cancellationToken);
        var warning = await PreviousStillOpenAsync(workOrder, today, cancellationToken)
                      ?? await RecentRepairAsync(entry.AssetId, trigger, now, cancellationToken);
        notifications.Send(staff, warning is null
            ? $"{text} was made (due {due})."
            : $"{text} is due {due}, but {warning}. Keep it, move the deadline or cancel it.", workOrder.Id);
    }

    private static Case NewWorkOrder(
        MaintenanceTrigger plan, MaintenanceWorkOrderDetail detail, MaintenanceWorkOrderAsset entry, long categoryId, DateOnly due, DateTimeOffset now)
    {
        // Due at the end of its day.
        var dueAt = new DateTimeOffset(due.ToDateTime(new TimeOnly(23, 59)), MaintenanceSchedule.Vietnam).ToUniversalTime();
        var c = new Case
        {
            TriggerWorkOrderId = detail.Id,
            RoomId = entry.Asset.RoomId,
            AssetId = entry.AssetId,
            CategoryId = categoryId,
            Title = Case.FitTitle($"Preventive: {plan.Name}"),
            Description = $"Scheduled maintenance of {entry.Asset.Name}, due {due:yyyy-MM-dd} (plan #{plan.Id}). " +
                          (plan.Description is { } note ? $"{note} " : string.Empty) + "Go through every checklist item.",
            Status = CaseStatus.Approved,
            PriorityLevelId = detail.PriorityLevelId,
            StaffId = plan.StaffId,
            AssignedTechnicianId = entry.TechnicianId,
            SubmittedAt = now,
            PlanDueDate = due,
            DueAt = dueAt,
            Tasks = detail.Checklist.Tasks
                .OrderBy(t => t.Id)
                .Select(t => new CaseTask { Name = t.Name, Status = CaseTaskStatus.Pending })
                .ToList(),
        };

        // The job has no account: the history rows are written in the name of the plan's staff member.
        c.History.Add(new CaseStatusHistory
        {
            NewStatus = CaseStatus.Approved,
            ChangedById = plan.StaffId,
            ChangedAt = now,
            Reason = entry.Technician is { } technician
                ? $"Made by maintenance plan #{plan.Id} (due {due:yyyy-MM-dd}), assigned to {technician.FullName}."
                : $"Made by maintenance plan #{plan.Id} (due {due:yyyy-MM-dd}).",
        });

        return c;
    }

    /// <summary>
    /// Meeting note 18/11: a checklist has no service type, but every case needs a category. All work orders share this
    /// one; it is archived so nobody can pick it when reporting a problem.
    /// </summary>
    private async Task<long> PreventiveCategoryIdAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var category = await db.CaseCategories
            .SingleOrDefaultAsync(c => c.GroupName == PreventiveGroup && c.Name == PreventiveName, cancellationToken);
        if (category is null)
        {
            category = new CaseCategory { GroupName = PreventiveGroup, Name = PreventiveName, ArchivedAt = now };
            db.CaseCategories.Add(category);
            await db.SaveChangesAsync(cancellationToken);
        }

        return category.Id;
    }

    /// <summary>
    /// F2 step 7: the work order of an earlier period is past its day and still open. The new one is made all the same (the
    /// staff who do nothing must not lose a period), the staff choose to keep, move or cancel it. Null when none.
    /// </summary>
    private async Task<string?> PreviousStillOpenAsync(Case workOrder, DateOnly today, CancellationToken cancellationToken)
    {
        var previous = await db.Cases.AsNoTracking()
            .Where(c => c.TriggerWorkOrderId == workOrder.TriggerWorkOrderId && c.AssetId == workOrder.AssetId
                        && c.PlanDueDate < today && c.PlanDueDate < workOrder.PlanDueDate && !Finished.Contains(c.Status))
            .OrderByDescending(c => c.PlanDueDate)
            .Select(c => new { c.Id, c.PlanDueDate })
            .FirstOrDefaultAsync(cancellationToken);
        return previous is null
            ? null
            : $"the one due {previous.PlanDueDate:yyyy-MM-dd} is still open ({Case.CodeOf(previous.Id)})";
    }

    /// <summary>G3: an open case on the asset, or one closed within 10% of the period (P04). Null when none.</summary>
    private async Task<string?> RecentRepairAsync(long assetId, MaintenanceWorkOrderDetail trigger, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now.AddDays(-Math.Max(1, MaintenanceSchedule.PeriodDays(trigger) / 10));
        var last = await db.Cases.AsNoTracking()
            .Where(c => c.AssetId == assetId && c.TriggerWorkOrderId == null
                        && (!Finished.Contains(c.Status) || (c.ClosedAt != null && c.ClosedAt >= since)))
            .OrderByDescending(c => c.SubmittedAt)
            .Select(c => new { c.Id, c.Status })
            .FirstOrDefaultAsync(cancellationToken);
        return last is null
            ? null
            : last.Status == CaseStatus.Closed
                ? $"the asset was repaired recently ({Case.CodeOf(last.Id)})"
                : $"the asset has an open case ({Case.CodeOf(last.Id)})";
    }

    private async Task<List<long>> StaffOfBuildingAsync(long buildingId, CancellationToken cancellationToken) =>
        await db.StaffBuildingAssignments
            .Where(a => a.BuildingId == buildingId && a.Staff.Status == UserStatus.Active)
            .Select(a => a.StaffId)
            .ToListAsync(cancellationToken);
}

/// <summary>Runs <see cref="IMaintenanceGenerator"/> every Jobs:MaintenanceGeneratorMinutes (default hourly, safe to repeat).</summary>
internal sealed class MaintenanceGeneratorJob(
    IServiceScopeFactory scopes, IOptions<JobOptions> options, ILogger<MaintenanceGeneratorJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = options.Value.MaintenanceGeneratorMinutes;
        if (minutes <= 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var count = await scope.ServiceProvider.GetRequiredService<IMaintenanceGenerator>().RunOnceAsync(stoppingToken);
                if (count > 0)
                {
                    logger.LogInformation("Preventive maintenance: {Count} work order(s) made", count);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Preventive maintenance run failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
