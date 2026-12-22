using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Entities.Core;

/// <summary>
/// ERD: AuditLog(ID, TargetType, Operation, OldValue, NewValue, Time). Append-only: never updated or deleted.
/// The changed record is TargetType + <see cref="TargetId"/>; OldValue / NewValue (JSON) say what changed.
/// Meeting note (01/12, decision 20): the actions of every role are recorded, not only the Administrator's, so the actor is
/// <see cref="AccountId"/> instead of the ERD's AdminID. See ERD_v5_Thay_Doi_Khi_Code.md.
/// </summary>
public class AuditLog : Entity
{
    /// <summary>NOT IN ERD v5 (01/12, replaces AdminID): who did it, of any role.</summary>
    public long AccountId { get; set; }
    public Account Account { get; set; } = null!;

    /// <summary>ERD: TargetType -> AuditLogTargetType.ID (column target_type_id).</summary>
    public AuditTarget TargetType { get; set; }

    /// <summary>
    /// NOT IN ERD v5 (ERD review #1): the id of the changed record. No foreign key: the table depends on TargetType, and
    /// the record may be deleted later. Empty on old rows whose JSON names no id.
    /// </summary>
    public long? TargetId { get; set; }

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

    // 4 (change role) and 11 (import) were used until 18/11: do not reuse the numbers.
    Deactivate = 5,
    Reactivate = 6,
    ResetPassword = 7,
    Unlock = 8,
    Delete = 9,
    Retire = 10,

    /// <summary>01/12: one step of a workflow (approve, accept, complete, reject...); NewValue names it.</summary>
    Action = 12,

    /// <summary>BR-16: a refused sign-in on this account; NewValue says why. Nobody proved to be the account's owner.</summary>
    SignInFailed = 13,

    /// <summary>BR-18: too many wrong passwords locked the account.</summary>
    AccountLocked = 14,

    /// <summary>The user changed their own password.</summary>
    ChangePassword = 15,
}
