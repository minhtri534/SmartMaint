using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;

namespace SmartMaint.Api.Modules.Maintenance.Dtos;

// F2. Names match frontend/src/features/maintenance/types.ts.

// ----- checklist templates (ERD: CaseChecklists, ChecklistTasks) --------------------------------------------------

public sealed record ChecklistItemRequest(string Name);

public sealed record ChecklistRequest(string Name, string? Description, IReadOnlyList<ChecklistItemRequest> Tasks);

public sealed record ChecklistItemResponse(long Id, string Name);

/// <summary>Locked = a plan running or waiting for approval uses it: it can be copied, not edited.</summary>
public sealed record ChecklistResponse(
    long Id,
    string Name,
    string? Description,
    IReadOnlyList<ChecklistItemResponse> Tasks,
    int UsedByPlans,
    bool Locked = false);

// ----- plans (ERD: MaintenanceTriggers + MaintenanceWorkOrderDetails + MaintenanceWorkOrderAssets) ----------------
// Like UpKeep. Meeting note 01/12 (decision 21): the plan holds title, description, start and end date; each trigger
// holds the maintenance of one asset type (checklist, urgency, hours, how often, assets). Leader 01/12: each asset
// row has its own start date, end date and technician (the trigger's first due day and technician moved into the rows).

/// <summary>
/// One asset row of a trigger (Leader 01/12, like UpKeep's "Assets &amp; Locations"): the asset, its first due day
/// (<see cref="StartDate"/>) and last day (<see cref="EndDate"/>), both inside the plan's dates, and its default
/// technician (empty = the staff assigns each work order). ERD: MaintenanceWorkOrderAssets(StartTime, EndTime, Technician).
/// </summary>
public sealed record TriggerAssetRequest(long AssetId, long? TechnicianId, DateOnly StartDate, DateOnly EndDate);

/// <summary>
/// One trigger: a work order per asset every <see cref="Frequency"/> <see cref="FrequencyType"/>s from that asset's
/// start date to its end date, made <see cref="LeadDays"/> days ahead, with this checklist. Every asset is of
/// <see cref="AssetTypeId"/>; a client that does not send it yet gets the type its assets share.
/// <see cref="Version"/>: the plan version the form was opened with (unused for a new plan).
/// </summary>
public sealed record TriggerRequest(
    long ChecklistId,
    CasePriority Priority,
    decimal? EstimatedHours,
    int Frequency,
    FrequencyUnit FrequencyType,
    int LeadDays,
    IReadOnlyList<TriggerAssetRequest> Assets,
    long? AssetTypeId = null,
    int? Version = null);

/// <summary>
/// PM-02, the plan itself. Its end date (empty = no end) is the end of every trigger; moving it extends.
/// <see cref="AutoAddAssets"/> (council 21/12): new assets of its types join it by themselves; empty = keep as it is.
/// Turning it on or off alone keeps the approval. <see cref="Version"/>: the plan version the form was opened with.
/// </summary>
public sealed record PlanRequest(
    string Name, string? Description, DateOnly StartDate, DateOnly? EndDate, bool? AutoAddAssets = null,
    int? Version = null);

/// <summary>
/// PM-02, a new plan: the plan and its first trigger (a plan always has one, it gives the plan's building).
/// <see cref="AutoAddAssets"/>: empty = on.
/// </summary>
public sealed record NewPlanRequest(
    string Name, string? Description, DateOnly StartDate, DateOnly? EndDate, TriggerRequest Trigger,
    bool? AutoAddAssets = null);

/// <summary><see cref="Version"/>: the plan version the manager read, so a plan changed meanwhile is not approved unseen.</summary>
public sealed record ApprovePlanRequest(int? Version = null);

/// <summary><see cref="Version"/>: the plan version the manager read.</summary>
public sealed record RejectPlanRequest(string Reason, int? Version = null);

public enum PlanAction
{
    Edit,
    Approve,
    Reject,
    Pause,
    Resume,
    Archive,
}

public sealed record PersonRef(long Id, string FullName);

/// <summary>"Every 3 months".</summary>
public sealed record PlanEvery(int Frequency, FrequencyUnit FrequencyType);

public sealed record PlanAssetResponse(
    long AssetId,
    string AssetName,
    string RoomName,
    PersonRef? Technician,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateOnly? LastDueDate,
    DateOnly? NextDueDate,
    bool IsRetired,
    bool AutoAdded = false);

/// <summary>One trigger of a plan. Expired = the plan has an end date and no due day is left before it.</summary>
public sealed record PlanTriggerResponse(
    long Id,
    long AssetTypeId,
    string AssetTypeName,
    long ChecklistId,
    string ChecklistName,
    int ChecklistItems,
    decimal? EstimatedHours,
    CasePriority Priority,
    int Frequency,
    FrequencyUnit FrequencyType,
    int LeadDays,
    DateOnly StartDate,
    DateOnly? NextDueDate,
    bool Expired,
    int WorkOrderCount,
    IReadOnlyList<PlanAssetResponse> Assets);

/// <summary>
/// One row of PM-01. Expired = running or paused, but past the plan's end date: no work order is made until the staff
/// moves the end date later.
/// </summary>
public record PlanSummaryResponse(
    long Id,
    string Name,
    TriggerStatus Status,
    bool Expired,
    IReadOnlyList<PlanEvery> Every,
    long BuildingId,
    string BuildingName,
    int AssetCount,
    DateOnly? NextDueDate,
    PersonRef Staff,
    PersonRef? ApprovingManager,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool AutoAddAssets = true);

/// <summary>PM-03. The work orders are on their own tab (<see cref="PlanWorkOrderResponse"/>).</summary>
public sealed record PlanDetailResponse(
    long Id,
    string Name,
    TriggerStatus Status,
    bool Expired,
    IReadOnlyList<PlanEvery> Every,
    long BuildingId,
    string BuildingName,
    int AssetCount,
    DateOnly? NextDueDate,
    PersonRef Staff,
    PersonRef? ApprovingManager,
    DateOnly StartDate,
    DateOnly? EndDate,
    string? Description,
    string? RejectReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastPaused,
    DateTimeOffset? LastTriggered,
    DateTimeOffset? ArchivedAt,
    IReadOnlyList<PlanTriggerResponse> Triggers,
    int WorkOrderCount,
    IReadOnlyList<PlanAction> AllowedActions,
    bool AutoAddAssets = true,
    int Version = 0)
    : PlanSummaryResponse(
        Id, Name, Status, Expired, Every, BuildingId, BuildingName, AssetCount, NextDueDate, Staff, ApprovingManager,
        StartDate, EndDate, AutoAddAssets);

/// <summary>A work order the plan made (a case): the "Work orders" tab, newest due day first.</summary>
public sealed record PlanWorkOrderResponse(
    long Id,
    string Code,
    long TriggerId,
    string AssetName,
    string? TechnicianName,
    CaseStatus Status,
    DateTimeOffset? DueAt,
    DateTimeOffset? ClosedAt);
