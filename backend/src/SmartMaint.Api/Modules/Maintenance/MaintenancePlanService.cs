using SmartMaint.Api.Entities.Buildings;
using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Maintenance.Dtos;
using SmartMaint.Api.Modules.Notifications;

namespace SmartMaint.Api.Modules.Maintenance;

/// <summary>
/// F2 plans (PM-01..03), shaped like UpKeep. Meeting note 01/12 (decision 21): a plan only holds its title, description,
/// start and end date; each trigger holds the maintenance of one asset type: checklist, urgency, hours, how often,
/// its first due day and its assets. The plan's dates bound every trigger: no work order outside them.
/// The staff of a building makes a plan (with its first trigger), a manager of that building approves or rejects it
/// (E10), then it runs until paused or archived. Moving only the plan's end date of a running plan keeps it running
/// (extending it); any other change, to the plan or to a trigger, sends it back for approval. The building of a plan is
/// the building of its assets (the ERD has no building column on MaintenanceTriggers).
/// </summary>
public interface IMaintenancePlanService
{
    Task<IReadOnlyList<PlanSummaryResponse>> ListAsync(CancellationToken cancellationToken);

    Task<PlanDetailResponse> GetAsync(long id, CancellationToken cancellationToken);

    /// <summary>Every work order the plan made, newest due day first (the "Work orders" tab).</summary>
    Task<IReadOnlyList<PlanWorkOrderResponse>> WorkOrdersAsync(long id, CancellationToken cancellationToken);

    /// <summary>Staff. The plan and its first trigger; it waits for a manager's approval.</summary>
    Task<PlanDetailResponse> CreateAsync(NewPlanRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Staff. The plan's own fields. Back to "pending approval", unless only the end date changed on a running or paused
    /// plan: then it keeps going (extending an expired plan).
    /// </summary>
    Task<PlanDetailResponse> UpdateAsync(long id, PlanRequest request, CancellationToken cancellationToken);

    /// <summary>Staff. A new trigger; the plan goes back for approval.</summary>
    Task<PlanDetailResponse> AddTriggerAsync(long id, TriggerRequest request, CancellationToken cancellationToken);

    /// <summary>Staff. Changes one trigger; the plan goes back for approval.</summary>
    Task<PlanDetailResponse> UpdateTriggerAsync(long id, long triggerId, TriggerRequest request, CancellationToken cancellationToken);

    /// <summary>Staff. Not the last trigger, nor one that made work orders; the plan goes back for approval.</summary>
    Task<PlanDetailResponse> DeleteTriggerAsync(long id, long triggerId, CancellationToken cancellationToken, int? version = null);

    /// <summary>
    /// Due days gone while the plan waited are skipped (like resuming): no work order is overdue when it is made.
    /// <paramref name="version"/> = the plan version the manager read; the plan changed since then: 409.
    /// </summary>
    Task<PlanDetailResponse> ApproveAsync(long id, CancellationToken cancellationToken, int? version = null);

    Task<PlanDetailResponse> RejectAsync(long id, RejectPlanRequest request, CancellationToken cancellationToken);
    Task<PlanDetailResponse> PauseAsync(long id, CancellationToken cancellationToken);

    /// <summary>Due days missed while paused are skipped; the next one counts from today.</summary>
    Task<PlanDetailResponse> ResumeAsync(long id, CancellationToken cancellationToken);

    /// <summary>For good: no edit, no new work orders; the ones already made go on.</summary>
    Task<PlanDetailResponse> ArchiveAsync(long id, CancellationToken cancellationToken);
}

internal sealed class MaintenancePlanService(
    AppDbContext db,
    ICurrentUser currentUser,
    IBuildingScope scope,
    INotificationService notifications,
    IAuditService audit,
    IMaintenanceGenerator generator,
    TimeProvider clock) : IMaintenancePlanService
{
    /// <summary>At most this many triggers in a plan (the form shows them as a list).</summary>
    public const int MaxTriggers = 10;

    // ----- reads ------------------------------------------------------------------------------------------------

    public async Task<IReadOnlyList<PlanSummaryResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var plans = await VisibleAsync(asTracking: false, cancellationToken);
        return plans.OrderBy(p => p.Status).ThenBy(p => p.Id)
            .Select(p => (PlanSummaryResponse)ToDetail(p, new Dictionary<long, int>())).ToList();
    }

    public async Task<PlanDetailResponse> GetAsync(long id, CancellationToken cancellationToken)
    {
        var plan = (await VisibleAsync(asTracking: false, cancellationToken)).SingleOrDefault(p => p.Id == id)
            ?? throw MaintenanceErrors.PlanNotFound();
        return ToDetail(plan, await WorkOrderCountsAsync(plan, cancellationToken));
    }

    public async Task<IReadOnlyList<PlanWorkOrderResponse>> WorkOrdersAsync(long id, CancellationToken cancellationToken)
    {
        var plan = (await VisibleAsync(asTracking: false, cancellationToken)).SingleOrDefault(p => p.Id == id)
            ?? throw MaintenanceErrors.PlanNotFound();
        var triggerIds = plan.Details.Select(d => d.Id).ToList();
        var rows = await db.Cases.AsNoTracking()
            .Where(c => c.TriggerWorkOrderId != null && triggerIds.Contains(c.TriggerWorkOrderId.Value))
            .OrderByDescending(c => c.DueAt).ThenByDescending(c => c.Id)
            .Select(c => new
            {
                c.Id,
                TriggerId = c.TriggerWorkOrderId!.Value,
                AssetName = c.Asset!.Name,
                TechnicianName = c.Technician == null ? null : c.Technician.FullName,
                c.Status,
                c.DueAt,
                c.ClosedAt,
            })
            .ToListAsync(cancellationToken);
        return rows
            .Select(c => new PlanWorkOrderResponse(
                c.Id, Case.CodeOf(c.Id), c.TriggerId, c.AssetName, c.TechnicianName, c.Status, c.DueAt, c.ClosedAt))
            .ToList();
    }

    // ----- the plan ---------------------------------------------------------------------------------------------

    public async Task<PlanDetailResponse> CreateAsync(NewPlanRequest request, CancellationToken cancellationToken)
    {
        if (request.StartDate < Earliest)
        {
            throw MaintenanceErrors.StartInPast();
        }

        var plan = new MaintenanceTrigger
        {
            StaffId = currentUser.Id, Status = TriggerStatus.PendingApproval, AutoAddAssets = request.AutoAddAssets ?? true,
        };
        ApplyPlan(plan, request.Name, request.Description, request.StartDate, request.EndDate);
        var (buildingId, typeId) = await CheckTriggerAsync(plan, null, request.Trigger, cancellationToken);
        var trigger = new MaintenanceWorkOrderDetail();
        plan.Details.Add(trigger);
        await ApplyTriggerAsync(trigger, request.Trigger, typeId, cancellationToken);
        db.MaintenanceTriggers.Add(plan);
        await NotifyManagersAsync(buildingId, $"Maintenance plan \"{plan.Name}\" waits for your approval.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // 01/12: every role is audited; the id exists only after the first save.
        Audit(plan, AuditOperation.Create, "create");
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(plan.Id, cancellationToken);
    }

    public async Task<PlanDetailResponse> UpdateAsync(long id, PlanRequest request, CancellationToken cancellationToken)
    {
        var plan = await FindAsync(id, PlanAction.Edit, cancellationToken, request.Version);
        var name = request.Name.Trim();
        var description = Clean(request.Description);
        var autoAdd = request.AutoAddAssets ?? plan.AutoAddAssets;
        var switchMoved = autoAdd != plan.AutoAddAssets;
        plan.AutoAddAssets = autoAdd;
        if (name == plan.Name && description == plan.Description && request.StartDate == plan.StartDate
            && request.EndDate == plan.EndDate)
        {
            // Nothing else changed: keep the approval. The auto-add switch alone needs none (council 21/12).
            if (switchMoved)
            {
                Audit(plan, AuditOperation.Update, autoAdd ? "auto add on" : "auto add off");
                await db.SaveChangesAsync(cancellationToken);
            }

            return await GetAsync(id, cancellationToken);
        }

        CheckWindow(plan.Details, request.StartDate, request.EndDate);
        var onlyEnd = name == plan.Name && description == plan.Description && request.StartDate == plan.StartDate;
        if (plan.Status is TriggerStatus.Active or TriggerStatus.Paused && onlyEnd)
        {
            // Only the end date moved: the approved plan keeps running (decision 18/11, "extend without approval").
            FollowPlanEnd(plan, plan.EndDate, request.EndDate);
            plan.EndDate = request.EndDate;
            SkipPastDueDays(plan);
            await NotifyManagersAsync(BuildingIdOf(plan), $"Maintenance plan \"{plan.Name}\": the end date was changed, it keeps running.", cancellationToken);
            Audit(plan, AuditOperation.Update, "extend");
        }
        else
        {
            if (request.StartDate != plan.StartDate && request.StartDate < Earliest)
            {
                throw MaintenanceErrors.StartInPast();
            }

            FollowPlanEnd(plan, plan.EndDate, request.EndDate);
            ApplyPlan(plan, name, description, request.StartDate, request.EndDate);
            await BackToApprovalAsync(plan, cancellationToken);
            Audit(plan, AuditOperation.Update, "edit");
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    // ----- triggers ---------------------------------------------------------------------------------------------

    public async Task<PlanDetailResponse> AddTriggerAsync(long id, TriggerRequest request, CancellationToken cancellationToken)
    {
        var plan = await FindAsync(id, PlanAction.Edit, cancellationToken, request.Version);
        if (plan.Details.Count >= MaxTriggers)
        {
            throw MaintenanceErrors.TooManyTriggers();
        }

        var (_, typeId) = await CheckTriggerAsync(plan, null, request, cancellationToken);
        var trigger = new MaintenanceWorkOrderDetail();
        plan.Details.Add(trigger);
        await ApplyTriggerAsync(trigger, request, typeId, cancellationToken);
        await BackToApprovalAsync(plan, cancellationToken);
        Audit(plan, AuditOperation.Update, "add trigger");
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<PlanDetailResponse> UpdateTriggerAsync(
        long id, long triggerId, TriggerRequest request, CancellationToken cancellationToken)
    {
        var plan = await FindAsync(id, PlanAction.Edit, cancellationToken, request.Version);
        var trigger = plan.Details.SingleOrDefault(d => d.Id == triggerId) ?? throw MaintenanceErrors.UnknownTrigger();
        if (Same(trigger, request))
        {
            return await GetAsync(id, cancellationToken); // nothing changed: keep the approval
        }

        var (_, typeId) = await CheckTriggerAsync(plan, trigger, request, cancellationToken);
        await ApplyTriggerAsync(trigger, request, typeId, cancellationToken);
        await BackToApprovalAsync(plan, cancellationToken);
        Audit(plan, AuditOperation.Update, "edit trigger");
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<PlanDetailResponse> DeleteTriggerAsync(
        long id, long triggerId, CancellationToken cancellationToken, int? version = null)
    {
        var plan = await FindAsync(id, PlanAction.Edit, cancellationToken, version);
        var trigger = plan.Details.SingleOrDefault(d => d.Id == triggerId) ?? throw MaintenanceErrors.UnknownTrigger();
        if (plan.Details.Count == 1)
        {
            throw MaintenanceErrors.LastTrigger();
        }

        // The work orders point at their trigger: one that made any stays (archive the plan, or end it, instead).
        if (await db.Cases.AnyAsync(c => c.TriggerWorkOrderId == triggerId, cancellationToken))
        {
            throw MaintenanceErrors.TriggerHasWorkOrders();
        }

        var buildingId = BuildingIdOf(plan);
        plan.Details.Remove(trigger);
        db.MaintenanceWorkOrderDetails.Remove(trigger);
        await BackToApprovalAsync(plan, cancellationToken, buildingId);
        Audit(plan, AuditOperation.Update, "delete trigger");
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    // ----- approval and life cycle ------------------------------------------------------------------------------

    public Task<PlanDetailResponse> ApproveAsync(long id, CancellationToken cancellationToken, int? version = null) =>
        ActAsync(id, PlanAction.Approve, plan =>
        {
            plan.Status = TriggerStatus.Active;
            var skipped = SkipPastDueDays(plan);
            plan.ApprovingManagerId = currentUser.Id;
            plan.RejectReason = null;
            notifications.Send([plan.StaffId], $"Maintenance plan \"{plan.Name}\" was approved and is running." +
                (skipped > 0 ? $" Skipped {skipped} due day(s) already past." : string.Empty));
        }, cancellationToken, version, makeDueWorkOrders: true);

    public Task<PlanDetailResponse> RejectAsync(long id, RejectPlanRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, PlanAction.Reject, plan =>
        {
            plan.Status = TriggerStatus.Rejected;
            plan.ApprovingManagerId = currentUser.Id;
            plan.RejectReason = request.Reason.Trim();
            notifications.Send([plan.StaffId], $"Maintenance plan \"{plan.Name}\" was rejected: {plan.RejectReason}");
        }, cancellationToken, request.Version);

    public Task<PlanDetailResponse> PauseAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, PlanAction.Pause, plan =>
        {
            plan.Status = TriggerStatus.Paused;
            plan.LastPaused = clock.GetUtcNow();
        }, cancellationToken);

    public Task<PlanDetailResponse> ResumeAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, PlanAction.Resume, plan =>
        {
            plan.Status = TriggerStatus.Active;
            SkipPastDueDays(plan);
        }, cancellationToken, makeDueWorkOrders: true);

    public Task<PlanDetailResponse> ArchiveAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, PlanAction.Archive, plan =>
        {
            plan.Status = TriggerStatus.Archived;
            plan.ArchivedAt = clock.GetUtcNow();
        }, cancellationToken);

    /// <param name="makeDueWorkOrders">
    /// The plan starts (again) running: make the work orders already within their lead time now, not at the next hourly
    /// run (Leader 09/12).
    /// </param>
    private async Task<PlanDetailResponse> ActAsync(
        long id, PlanAction action, Action<MaintenanceTrigger> apply, CancellationToken cancellationToken,
        int? version = null, bool makeDueWorkOrders = false)
    {
        var plan = await FindAsync(id, action, cancellationToken, version);
        apply(plan);
        Audit(plan, AuditOperation.Action, action.ToString().ToLowerInvariant());
        await db.SaveChangesAsync(cancellationToken);
        if (makeDueWorkOrders)
        {
            await generator.RunForPlanAsync(id, cancellationToken);
        }

        return await GetAsync(id, cancellationToken);
    }

    // ----- rules ------------------------------------------------------------------------------------------------

    /// <summary>Who may do what: staff of the building edit / pause / resume / archive; managers of the building approve.</summary>
    private IReadOnlyList<PlanAction> AllowedActions(MaintenanceTrigger plan) => currentUser.Role switch
    {
        UserRole.Staff => plan.Status switch
        {
            TriggerStatus.PendingApproval or TriggerStatus.Rejected => [PlanAction.Edit, PlanAction.Archive],
            TriggerStatus.Active => [PlanAction.Edit, PlanAction.Pause, PlanAction.Archive],
            TriggerStatus.Paused => [PlanAction.Edit, PlanAction.Resume, PlanAction.Archive],
            _ => [],
        },
        UserRole.Manager when plan.Status == TriggerStatus.PendingApproval => [PlanAction.Approve, PlanAction.Reject],
        _ => [],
    };

    /// <param name="version">The plan version the caller read (null = not sent).</param>
    private async Task<MaintenanceTrigger> FindAsync(
        long id, PlanAction action, CancellationToken cancellationToken, int? version = null)
    {
        var plan = (await VisibleAsync(asTracking: true, cancellationToken)).SingleOrDefault(p => p.Id == id)
            ?? throw MaintenanceErrors.PlanNotFound();
        plan.EnsureVersion(version);
        return AllowedActions(plan).Contains(action) ? plan : throw MaintenanceErrors.ActionNotAllowed();
    }

    /// <summary>The plans of the caller's buildings (B3). Small numbers: filtered in memory after one query.</summary>
    private async Task<List<MaintenanceTrigger>> VisibleAsync(bool asTracking, CancellationToken cancellationToken)
    {
        var buildingIds = await scope.GetBuildingIdsAsync(cancellationToken);
        var query = db.MaintenanceTriggers
            .Include(p => p.Staff)
            .Include(p => p.ApprovingManager)
            .Include(p => p.Details).ThenInclude(d => d.Checklist).ThenInclude(c => c.Tasks)
            .Include(p => p.Details).ThenInclude(d => d.PriorityLevel)
            .Include(p => p.Details).ThenInclude(d => d.AssetType)
            .Include(p => p.Details).ThenInclude(d => d.Assets).ThenInclude(a => a.Technician)
            .Include(p => p.Details).ThenInclude(d => d.Assets).ThenInclude(a => a.Asset)
            .ThenInclude(a => a.Room).ThenInclude(r => r.Floor).ThenInclude(f => f.Building)
            .AsSplitQuery();
        var plans = asTracking ? await query.ToListAsync(cancellationToken) : await query.AsNoTracking().ToListAsync(cancellationToken);
        return plans.Where(p => buildingIds is not null && BuildingOf(p) is { } b && buildingIds.Contains(b.Id)).ToList();
    }

    private static Entities.Buildings.Building? BuildingOf(MaintenanceTrigger plan) =>
        plan.Details.SelectMany(d => d.Assets).Select(a => a.Asset?.Room?.Floor?.Building).FirstOrDefault(b => b is not null);

    private static long BuildingIdOf(MaintenanceTrigger plan) => BuildingOf(plan)?.Id ?? 0;

    /// <summary>A new first due day or plan start cannot be in the past (one day of slack for the time zone).</summary>
    private DateOnly Earliest => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-1);

    /// <summary>
    /// New plan dates: every asset row still starts inside them (its end follows the plan's end, see FollowPlanEnd).
    /// </summary>
    private static void CheckWindow(IEnumerable<MaintenanceWorkOrderDetail> triggers, DateOnly start, DateOnly? end)
    {
        if (triggers.SelectMany(t => t.Assets).Any(a => !Inside(a.StartTime, start, end)))
        {
            throw MaintenanceErrors.TriggerOutsidePlan();
        }
    }

    private static bool Inside(DateOnly day, DateOnly start, DateOnly? end) => day >= start && (end is null || day <= end);

    /// <summary>
    /// Checks one trigger and returns the plan's building and the trigger's asset type: its checklist exists, its assets are
    /// in service, of that type, in one building the caller looks after and the same as the plan's other triggers, none of
    /// them in another trigger of the plan; its technicians are active; each asset row's start and end lie inside the plan's
    /// dates, and a row's start that is new or moved is not in the past.
    /// </summary>
    private async Task<(long BuildingId, long AssetTypeId)> CheckTriggerAsync(
        MaintenanceTrigger plan, MaintenanceWorkOrderDetail? existing, TriggerRequest request, CancellationToken cancellationToken)
    {
        if (!await db.CaseChecklists.AnyAsync(c => c.Id == request.ChecklistId, cancellationToken))
        {
            throw MaintenanceErrors.ChecklistNotFound();
        }

        foreach (var row in request.Assets)
        {
            var before = existing?.Assets.SingleOrDefault(a => a.AssetId == row.AssetId);
            if ((before is null || before.StartTime != row.StartDate) && row.StartDate < Earliest)
            {
                throw MaintenanceErrors.StartInPast();
            }

            if (!Inside(row.StartDate, plan.StartDate, plan.EndDate) || !Inside(row.EndDate, plan.StartDate, plan.EndDate))
            {
                throw MaintenanceErrors.TriggerOutsidePlan();
            }
        }

        var assetIds = request.Assets.Select(a => a.AssetId).Distinct().ToList();
        var assets = await db.Assets.AsNoTracking()
            .Where(a => assetIds.Contains(a.Id) && a.RetiredAt == null)
            .Select(a => new { a.Id, a.TypeId, a.Room.Floor.BuildingId, a.Type.Tracking })
            .ToListAsync(cancellationToken);
        if (assets.Count != assetIds.Count)
        {
            throw MaintenanceErrors.UnknownAsset();
        }

        // Council 21/12: only assets tracked one by one are serviced on a plan; a lot (bulk) is repaired on a case.
        if (assets.Any(a => a.Tracking == AssetTracking.Bulk))
        {
            throw Assets.AssetErrors.BulkInPlan();
        }

        var typeId = request.AssetTypeId ?? assets[0].TypeId;
        if (assets.Any(a => a.TypeId != typeId))
        {
            throw MaintenanceErrors.AssetsOfAnotherType();
        }

        var buildingIds = await scope.GetBuildingIdsAsync(cancellationToken) ?? [];
        var others = plan.Details.Where(d => d != existing).ToList();
        var planBuilding = others.SelectMany(d => d.Assets).Select(a => a.Asset?.Room?.Floor?.BuildingId).FirstOrDefault(b => b is not null);
        var building = assets.Select(a => a.BuildingId).Distinct().ToList();
        if (building.Count != 1 || !buildingIds.Contains(building[0]) || (planBuilding is { } b && b != building[0]))
        {
            throw MaintenanceErrors.AssetsInSeveralBuildings();
        }

        // One asset, one trigger: the same asset in two triggers would get two work orders per period.
        if (others.SelectMany(d => d.Assets).Any(a => assetIds.Contains(a.AssetId)))
        {
            throw MaintenanceErrors.AssetInAnotherTrigger();
        }

        var technicianIds = request.Assets.Where(a => a.TechnicianId is not null).Select(a => a.TechnicianId!.Value).Distinct().ToList();
        if (await db.Technicians.CountAsync(t => technicianIds.Contains(t.Id) && t.Status == UserStatus.Active, cancellationToken)
            != technicianIds.Count)
        {
            throw MaintenanceErrors.UnknownTechnician();
        }

        return (building[0], typeId);
    }

    private static bool Same(MaintenanceWorkOrderDetail t, TriggerRequest r) =>
        (r.AssetTypeId ?? t.AssetTypeId) == t.AssetTypeId
        && t.ChecklistId == r.ChecklistId && t.PriorityLevel.Code == r.Priority && t.EstimatedHours == r.EstimatedHours
        && t.Frequency == r.Frequency && t.FrequencyType == r.FrequencyType && t.LeadDays == r.LeadDays
        && t.Assets.OrderBy(a => a.AssetId).Select(a => (a.AssetId, a.TechnicianId, a.StartTime, a.EndTime))
            .SequenceEqual(r.Assets.OrderBy(a => a.AssetId).Select(a => (a.AssetId, a.TechnicianId, a.StartDate, (DateOnly?)a.EndDate)));

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static void ApplyPlan(MaintenanceTrigger plan, string name, string? description, DateOnly start, DateOnly? end)
    {
        plan.Name = name.Trim();
        plan.Description = Clean(description);
        plan.StartDate = start;
        plan.EndDate = end;
    }

    private async Task ApplyTriggerAsync(
        MaintenanceWorkOrderDetail trigger, TriggerRequest r, long typeId, CancellationToken cancellationToken)
    {
        trigger.AssetTypeId = typeId;
        trigger.ChecklistId = r.ChecklistId;
        trigger.EstimatedHours = r.EstimatedHours;
        trigger.PriorityLevelId = (await db.PriorityLevels.SingleAsync(p => p.Code == r.Priority, cancellationToken)).Id;
        trigger.Frequency = r.Frequency;
        trigger.FrequencyType = r.FrequencyType;
        trigger.LeadDays = r.LeadDays;

        // Changes only what differs: an asset that stays keeps its schedule position (LastDueDate) unless its own start
        // moved, so an edit never makes a work order twice; removing and re-adding the same (trigger, asset) key in one save
        // is not allowed by EF.
        db.MaintenanceWorkOrderAssets.RemoveRange(trigger.Assets.Where(a => r.Assets.All(x => x.AssetId != a.AssetId)).ToList());
        foreach (var x in r.Assets)
        {
            var row = trigger.Assets.SingleOrDefault(a => a.AssetId == x.AssetId);
            if (row is null)
            {
                row = new MaintenanceWorkOrderAsset { AssetId = x.AssetId, StartTime = x.StartDate };
                trigger.Assets.Add(row);
            }
            else if (row.StartTime != x.StartDate)
            {
                row.StartTime = x.StartDate;
                row.LastDueDate = null;
            }

            row.EndTime = x.EndDate;
            row.TechnicianId = x.TechnicianId;
        }
    }

    /// <summary>
    /// The plan's end date moved: the asset rows that ended with the plan (or now end after it) follow it, so moving the end
    /// later still extends a running plan (decision 18/11); rows that end earlier keep their own end.
    /// </summary>
    private static void FollowPlanEnd(MaintenanceTrigger plan, DateOnly? oldEnd, DateOnly? newEnd)
    {
        if (oldEnd == newEnd)
        {
            return;
        }

        foreach (var row in plan.Details.SelectMany(d => d.Assets))
        {
            if (row.EndTime == oldEnd || (newEnd is { } end && row.EndTime > end))
            {
                row.EndTime = newEnd;
            }
        }
    }

    /// <summary>A change to a running, paused or rejected plan sends it back to the building manager (E10).</summary>
    private async Task BackToApprovalAsync(MaintenanceTrigger plan, CancellationToken cancellationToken, long? buildingId = null)
    {
        var wasPending = plan.Status == TriggerStatus.PendingApproval;
        plan.Status = TriggerStatus.PendingApproval;
        plan.ApprovingManagerId = null;
        plan.RejectReason = null;
        db.Touch(plan); // often only a trigger or its rows changed: the manager's open page is old all the same
        await NotifyManagersAsync(buildingId ?? BuildingIdOf(plan), wasPending
            ? $"Maintenance plan \"{plan.Name}\" was changed while waiting for your approval."
            : $"Maintenance plan \"{plan.Name}\" was changed and waits for your approval again.", cancellationToken);
    }

    /// <summary>
    /// Leaves out the due days before today, so the next work order of each asset is for the first day of its fixed
    /// schedule that is today or later (F2: the next due day counts from the day the plan runs again). Returns the most
    /// days one asset lost.
    /// </summary>
    private int SkipPastDueDays(MaintenanceTrigger plan)
    {
        var today = MaintenanceSchedule.Today(clock);
        return plan.Details
            .SelectMany(trigger => trigger.Assets.Select(asset => MaintenanceSchedule.SkipBefore(asset, trigger, today)))
            .DefaultIfEmpty().Max();
    }

    private async Task NotifyManagersAsync(long buildingId, string details, CancellationToken cancellationToken)
    {
        var managers = await db.ManagerBuildingAssignments
            .Where(a => a.BuildingId == buildingId && a.Manager.Status == UserStatus.Active)
            .Select(a => a.ManagerId).ToListAsync(cancellationToken);
        notifications.Send(managers, details);
    }

    /// <summary>01/12 (decision 20): every role's actions are audited.</summary>
    private void Audit(MaintenanceTrigger plan, AuditOperation operation, string action) =>
        audit.Record(AuditTarget.MaintenancePlan, plan.Id, operation, null,
            new { plan.Id, Name = plan.Name, Action = action, Status = plan.Status.ToString() });

    // ----- mapping ----------------------------------------------------------------------------------------------

    private async Task<Dictionary<long, int>> WorkOrderCountsAsync(MaintenanceTrigger plan, CancellationToken cancellationToken)
    {
        var triggerIds = plan.Details.Select(d => d.Id).ToList();
        return await db.Cases
            .Where(c => c.TriggerWorkOrderId != null && triggerIds.Contains(c.TriggerWorkOrderId.Value))
            .GroupBy(c => c.TriggerWorkOrderId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
    }

    private PlanDetailResponse ToDetail(MaintenanceTrigger p, IReadOnlyDictionary<long, int> workOrders)
    {
        var building = BuildingOf(p)!;
        var triggers = p.Details
            .OrderBy(d => d.Id)
            .Select(d =>
            {
                var assets = d.Assets
                    .OrderBy(a => a.Asset.Name)
                    .Select(a => new PlanAssetResponse(
                        a.AssetId, a.Asset.Name, a.Asset.Room.RoomNumber,
                        a.Technician is null ? null : new PersonRef(a.Technician.Id, a.Technician.FullName),
                        a.StartTime, a.EndTime, a.LastDueDate, MaintenanceSchedule.NextDue(a, d), a.Asset.IsRetired,
                        a.AutoAdded))
                    .ToList();
                return new PlanTriggerResponse(
                    d.Id, d.AssetTypeId, d.AssetType.Name, d.ChecklistId, d.Checklist.Name, d.Checklist.Tasks.Count, d.EstimatedHours, d.PriorityLevel.Code,
                    d.Frequency, d.FrequencyType, d.LeadDays, d.Assets.Min(a => (DateOnly?)a.StartTime) ?? p.StartDate, // no row left: its assets moved to another building
                    assets.Where(a => !a.IsRetired).Min(a => a.NextDueDate), MaintenanceSchedule.Expired(d),
                    workOrders.GetValueOrDefault(d.Id), assets);
            })
            .ToList();
        var stopped = p.Status is TriggerStatus.Archived or TriggerStatus.Rejected;
        var expired = p.Status is TriggerStatus.Active or TriggerStatus.Paused && triggers.All(t => t.Expired);

        return new PlanDetailResponse(
            p.Id, p.Name, p.Status, expired,
            triggers.Select(t => new PlanEvery(t.Frequency, t.FrequencyType)).Distinct().ToList(),
            building.Id, building.Name, triggers.Sum(t => t.Assets.Count),
            stopped ? null : triggers.Min(t => t.NextDueDate),
            new PersonRef(p.Staff.Id, p.Staff.FullName),
            p.ApprovingManager is null ? null : new PersonRef(p.ApprovingManager.Id, p.ApprovingManager.FullName),
            p.StartDate, p.EndDate,
            p.Description, p.RejectReason, p.CreatedAt, p.LastPaused, p.LastTriggered, p.ArchivedAt,
            triggers, workOrders.Values.Sum(), AllowedActions(p), p.AutoAddAssets, p.Version);
    }
}
