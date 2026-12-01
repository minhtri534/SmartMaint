using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Entities.Core;

/// <summary>
/// ERD: AuditLog(ID, AdminID, TargetType, Operation, OldValue, NewValue, Time). Append-only: never updated or deleted.
/// There is no TargetID column, so the changed record is identified inside OldValue / NewValue (JSON with its id or code).
/// Meeting note (01/12, decision 20): the actions of every role are recorded, not only the Administrator's, so the actor is
/// <see cref="AccountId"/>; <see cref="AdminId"/> (the ERD column) is still filled when the actor is an Administrator.
/// See ERD_v5_Thay_Doi_Khi_Code.md.
/// </summary>
public class AuditLog : Entity
{
    /// <summary>ERD: AdminID. Since 01/12 only set for an Administrator's action (empty for the other roles).</summary>
    public long? AdminId { get; set; }
    public Admin? Admin { get; set; }

    /// <summary>
    /// NOT IN ERD v5 (01/12): who did it, of any role. Empty only on rows written by the code deployed before 01/12
    /// after the migration ran (those have <see cref="AdminId"/>).
    /// </summary>
    public long? AccountId { get; set; }
    public Account? Account { get; set; }

    /// <summary>ERD: TargetType -> AuditLogTargetType.ID (column target_type_id).</summary>
    public AuditTarget TargetType { get; set; }

    /// <summary>ERD: Operation -> AuditLogTargetOperation.ID (column operation_id).</summary>
    public AuditOperation Operation { get; set; }

    /// <summary>JSON of the record before the change (null on create / sign-in).</summary>
    public string? OldValue { get; set; }

    /// <summary>JSON of the record after the change.</summary>
    public string? NewValue { get; set; }

    /// <summary>ERD: Time.</summary>
    public DateTimeOffset OccurredAt { get; set; }
}

/// <summary>ERD: AuditLogTargetType(ID, Name) — what kind of record was changed.</summary>
public enum AuditTarget
{
    Account = 1,
    PriorityLevel = 2,

    // F1 (Administrator keeps places, assets and lists)
    Building = 3,
    Floor = 4,
    Room = 5,
    Asset = 6,
    CaseCategory = 7,
    AssetCategory = 8,
    AssetType = 9,
    Manufacturer = 10,
    Specialty = 11,

    // 01/12: every role's actions are recorded
    Case = 12,
    MaintenancePlan = 13,
    AssetChangeList = 14,
    Checklist = 15,
}

/// <summary>ERD: AuditLogTargetOperation(ID, Name) — what was done.</summary>
public enum AuditOperation
{
    SignIn = 1,
    Create = 2,
    Update = 3,
    ChangeRole = 4,
    Deactivate = 5,
    Reactivate = 6,
    ResetPassword = 7,
    Unlock = 8,
    Delete = 9,
    Retire = 10,
    Import = 11,

    /// <summary>01/12: one step of a workflow (approve, accept, complete, reject...); NewValue names it.</summary>
    Action = 12,
}
