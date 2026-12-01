using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;

namespace SmartMaint.Api.Entities.Maintenance;

// F2 (Trí) — preventive maintenance. Tables as in the ERD (Drive, logical page); NOT IN ERD v5 columns are listed in
// docs/database/ERD_v5_Thay_Doi_Khi_Code.md.
//
// How the tables fit (meeting note 18/11, like UpKeep): a plan (MaintenanceTrigger) holds the work-order template (name,
// checklist, urgency, hours) and is approved by a manager. It has one or more triggers (MaintenanceWorkOrderDetails):
// each repeats every N days / weeks / months / years from a start day until an optional end day, for some assets
// (MaintenanceWorkOrderAssets, with the default technician). The template columns of the ERD stay on the trigger rows,
// the same values on every trigger of a plan. Every period the job makes one Case per asset (Cases.TriggerWorkOrder)
// with one CaseTask per checklist item; the technician marks each task.

/// <summary>ERD: FrequencyType(ID, Name) — the unit of MaintenanceTriggers.Frequency.</summary>
public enum FrequencyUnit
{
    Day = 1,
    Week = 2,
    Month = 3,
    Year = 4,
}

/// <summary>ERD: TriggerStatuses(ID, Name). E12: "pending / approved / rejected..." are rows, not columns.</summary>
public enum TriggerStatus
{
    PendingApproval = 1,
    Active = 2,
    Rejected = 3,
    Paused = 4,

    /// <summary>
    /// Was "ended" until 19/11 (same row). Archived for good, like UpKeep: no edit, no new work orders; the ones already
    /// made go on. A plan whose triggers passed their end day is not archived: it shows "Expired" and can be extended.
    /// </summary>
    Archived = 5,
}

/// <summary>ERD: TaskStatuses(ID, Name) — the result of one checklist item (ERD review #13: a result, not progress).</summary>
public enum CaseTaskStatus
{
    Pending = 1,
    Pass = 2,
    Fail = 3,
    NotApplicable = 4,

    /// <summary>
    /// NOT IN ERD v5 (meeting note 18/11): not finished when the case was given to another technician; it goes on in
    /// the new case (a copy), and stays here so the old case keeps its whole task list.
    /// </summary>
    Moved = 5,
}

/// <summary>Who finished a task (NOT IN ERD v5, meeting 07/11). Stored as text + CHECK.</summary>
public enum TaskDoneBy
{
    Technician,
    ThirdParty,
}

/// <summary>ERD: CaseChecklists(ID, Name, Description, Category) — a checklist template for a service type.</summary>
public class CaseChecklist : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>ERD: Category -> CaseCategories. The generated cases get this service type.</summary>
    public long CategoryId { get; set; }
    public CaseCategory Category { get; set; } = null!;

    public List<ChecklistTask> Tasks { get; set; } = [];
}

/// <summary>ERD: ChecklistTasks(ID, Name, Description, Checklist) — one item of a template.</summary>
public class ChecklistTask : AuditableEntity
{
    public long ChecklistId { get; set; }
    public CaseChecklist Checklist { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

/// <summary>
/// ERD: MaintenanceTriggers(ID, Frequency, FrequencyType, Staff, ApprovingManager, Status, LastPaused, LastTriggered) —
/// a preventive maintenance plan. E10: a manager approves it before it runs.
/// </summary>
public class MaintenanceTrigger : AuditableEntity
{
    /// <summary>
    /// NOT IN ERD v5 (meeting note 18/11): the plan's name, also the title of its work orders. Empty on plans made by the
    /// code deployed before 19/11: "checklist · building" is shown.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>NOT IN ERD v5 (meeting note 18/11): what the technician should know, copied into each work order.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// NOT IN ERD v5 (meeting note 01/12, decision 21): the plan's dates bound every trigger: no first due day before
    /// <see cref="StartDate"/>, no work order after <see cref="EndDate"/> (empty = no end). Moving the end date later
    /// extends a running plan without a new approval. Empty only on plans made before 01/12 and not yet backfilled.
    /// </summary>
    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    /// <summary>
    /// ERD: every Frequency FrequencyType. Since 19/11 each trigger (<see cref="MaintenanceWorkOrderDetail"/>) has its
    /// own; this keeps the first trigger's value for the code deployed before.
    /// </summary>
    public int Frequency { get; set; }

    /// <summary>ERD: FrequencyType -> FrequencyType.ID (column frequency_type_id). See <see cref="Frequency"/>.</summary>
    public FrequencyUnit FrequencyType { get; set; }

    /// <summary>ERD: Staff — who made the plan.</summary>
    public long StaffId { get; set; }
    public Staff Staff { get; set; } = null!;

    /// <summary>ERD: ApprovingManager — set when a manager approves or rejects.</summary>
    public long? ApprovingManagerId { get; set; }
    public Manager? ApprovingManager { get; set; }

    /// <summary>ERD: Status -> TriggerStatuses.ID (column status_id).</summary>
    public TriggerStatus Status { get; set; }

    public DateTimeOffset? LastPaused { get; set; }

    /// <summary>When the job last made work orders for this plan.</summary>
    public DateTimeOffset? LastTriggered { get; set; }

    /// <summary>NOT IN ERD v5: the first trigger's lead days, kept for the code deployed before 19/11.</summary>
    public int LeadDays { get; set; } = 3;

    /// <summary>NOT IN ERD v5 (meeting note 18/11): when the plan was archived.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>NOT IN ERD v5 (ERD review #10): why the manager rejected it, shown to the staff member.</summary>
    public string? RejectReason { get; set; }

    public List<MaintenanceWorkOrderDetail> Details { get; set; } = [];
}

/// <summary>
/// ERD: MaintenanceWorkOrderDetails(ID, Trigger, Checklist, EstimatedHours, PriorityLevel) — since 19/11 one trigger
/// (schedule) of a plan; since 01/12 (decision 21) each trigger has its own checklist, hours and urgency (the maintenance
/// of one kind of asset). Its <see cref="EndDate"/> is kept equal to the plan's end date.
/// </summary>
public class MaintenanceWorkOrderDetail : AuditableEntity
{
    public long TriggerId { get; set; }
    public MaintenanceTrigger Trigger { get; set; } = null!;

    /// <summary>NOT IN ERD v5 (meeting note 18/11): every <see cref="Frequency"/> <see cref="FrequencyType"/>s.</summary>
    public int Frequency { get; set; } = 1;

    /// <summary>NOT IN ERD v5: column frequency_type_id -> frequency_types.</summary>
    public FrequencyUnit FrequencyType { get; set; } = FrequencyUnit.Month;

    /// <summary>NOT IN ERD v5: work orders are made this many days before the due day (Leader 02/11: 3).</summary>
    public int LeadDays { get; set; } = 3;

    /// <summary>NOT IN ERD v5: the first due day. Each asset row keeps its own copy (StartTime) for its schedule.</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>NOT IN ERD v5: no work order is due after this day; empty = no end. Moving it later extends the plan.</summary>
    public DateOnly? EndDate { get; set; }

    public long ChecklistId { get; set; }
    public CaseChecklist Checklist { get; set; } = null!;

    public decimal? EstimatedHours { get; set; }

    public long PriorityLevelId { get; set; }
    public PriorityLevel PriorityLevel { get; set; } = null!;

    public List<MaintenanceWorkOrderAsset> Assets { get; set; } = [];
}

/// <summary>
/// ERD: MaintenanceWorkOrderAssets(WorkOrderDetail, Asset, Technician, StartTime, EndTime) — one asset of a plan.
/// StartTime = the first due day of this asset, EndTime = the last day the plan applies to it (ERD review #3).
/// The schedule is fixed (Leader 02/11): due days are StartTime + n × frequency, late work does not move them.
/// </summary>
public class MaintenanceWorkOrderAsset
{
    public long WorkOrderDetailId { get; set; }
    public MaintenanceWorkOrderDetail WorkOrderDetail { get; set; } = null!;

    public long AssetId { get; set; }
    public Asset Asset { get; set; } = null!;

    /// <summary>The default technician; empty = the staff member assigns each work order.</summary>
    public long? TechnicianId { get; set; }
    public Technician? Technician { get; set; }

    public DateOnly StartTime { get; set; }
    public DateOnly? EndTime { get; set; }

    /// <summary>NOT IN ERD v5 (ERD review #3): the due day of the last work order made for this asset.</summary>
    public DateOnly? LastDueDate { get; set; }
}

/// <summary>ERD: CaseTasks(ID, Name, Description, Status, Case) — one checklist item of a generated work order.</summary>
public class CaseTask : AuditableEntity
{
    public long CaseId { get; set; }
    public Case Case { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>ERD: Status -> TaskStatuses.ID (column status_id).</summary>
    public CaseTaskStatus Status { get; set; }

    /// <summary>
    /// NOT IN ERD v5 (ERD review #6): the repair case made from this failed item (BR-07). Empty for a failed item the
    /// technician fixed on the spot.
    /// </summary>
    public long? RepairCaseId { get; set; }
    public Case? RepairCase { get; set; }

    /// <summary>
    /// NOT IN ERD v5 (meeting 07/11): who finished the item and when, for the KPI and the costs. The staff marks the items
    /// an outside party did; the technician can no longer change those.
    /// </summary>
    public TaskDoneBy? DoneBy { get; set; }
    public DateTimeOffset? DoneAt { get; set; }

    public List<TaskNote> Notes { get; set; } = [];
    public List<TaskImage> Images { get; set; } = [];
}

/// <summary>ERD: TaskNotes(ID, Note, Task).</summary>
public class TaskNote : AuditableEntity
{
    public long TaskId { get; set; }
    public CaseTask Task { get; set; } = null!;
    public string Note { get; set; } = string.Empty;
}

/// <summary>ERD: TaskImages(ID, Image, Notes, Task). Image = storage path, like CaseImages.</summary>
public class TaskImage : AuditableEntity
{
    public long TaskId { get; set; }
    public CaseTask Task { get; set; } = null!;
    public string Image { get; set; } = string.Empty;
    public string? Notes { get; set; }
}
