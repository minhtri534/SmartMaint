namespace SmartMaint.Api.Entities.Cases;

/// <summary>
/// The 10 case statuses (F3 page 5). ERD: CaseStatuses(ID, Name) — the value is the row ID, the name is the snake_case
/// text the API sends ("in_progress", "on_hold"...). Meeting 07/11: "Assigned" (id 3) is gone, the staff chooses the
/// technician on approval; the ids of the other rows stay.
/// </summary>
public enum CaseStatus
{
    Pending = 1,
    Approved = 2,
    Accepted = 4,
    InProgress = 5,
    OnHold = 6,
    Completed = 7,
    Closed = 8,
    Reopened = 9,
    Rejected = 10,
    Cancelled = 11,
}

/// <summary>Urgency level. The lookup row (priority_levels) holds the SLA hours of each level.</summary>
public enum CasePriority
{
    Emergency,
    High,
    Normal,
    Low,
}

/// <summary>What an on-hold case waits for (F5). A technician's plain hold has none (meeting 07/11).</summary>
public enum HoldReason
{
    WaitingStaffDecision,
    WaitingThirdParty,
}

public enum CaseImageKind
{
    Report,

    /// <summary>F5: the technician's assessment photos.</summary>
    Assessment,
}

/// <summary>
/// What a status history row records. StatusChange (the default) is any step to another status; the others are what F6
/// counts and the lines of the F4 emergency log.
/// </summary>
public enum CaseEventType
{
    StatusChange,

    /// <summary>O09: the staff moved the deadline.</summary>
    DeadlineMoved,

    /// <summary>K04: an emergency went back to F3 (may be saved together with a status change).</summary>
    NotAnEmergency,

    /// <summary>F5: the technician asked for an outside party (the hold starts here).</summary>
    OutsideRequested,

    /// <summary>F5: the staff handed the job to an outside party (a hold may start here too).</summary>
    HandedOver,

    LogThirdParty,
    LogWorkaround,
    LogCustomerUpdate,
    LogOther,
}

/// <summary>What a cost line is. Labour = the line the system writes when the work is completed (E9).</summary>
public enum CostKind
{
    Other,
    Labour,
}

/// <summary>The alerts of the background jobs, each sent once per case.</summary>
public enum CaseAlertKind
{
    /// <summary>The deadline is near (SlaReminder).</summary>
    SlaWarning,

    /// <summary>The deadline passed (SlaReminder).</summary>
    SlaOverdue,

    /// <summary>F4: the technician has not accepted the emergency (EmergencyWatch).</summary>
    AcceptReminder,

    /// <summary>F4: nobody acknowledged the emergency; told to the backup staff, then to the managers (EmergencyWatch).</summary>
    BackupAlert,
    ManagerAlert,

    /// <summary>
    /// 03/12: a customer's Emergency request still waits for the staff's review (Pending): 10 minutes after it was sent
    /// every active staff member of the building is reminded, after 30 minutes its managers (EmergencyWatch).
    /// </summary>
    PendingStaffAlert,
    PendingManagerAlert,
}

/// <summary>What the staff did with the customer's "not fixed" report.</summary>
public enum NotFixedAnswer
{
    Reopened,
    Declined,
}

/// <summary>F4 step ⑫: what the post-incident report proposes so it does not happen again.</summary>
public enum IncidentFollowUp
{
    None,

    /// <summary>Make a preventive maintenance plan (F2).</summary>
    PreventivePlan,

    /// <summary>Consider replacing the asset (F5).</summary>
    ReplacementReview,
}
