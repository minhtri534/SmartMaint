using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Entities.Cases;

// What happens to some cases only, taken out of the wide cases table (database cleanup phase 2, 02/12). All NOT IN ERD v5
// (the ERD has only Cases.TimeOutsourced): docs/database/ERD_v5_Thay_Doi_Khi_Code.md.

/// <summary>
/// An alert a background job sent about a case, so that it goes out once. Key (CaseId, Kind). The row is removed when the
/// alert may go out again (the deadline moved, another technician, the case was reopened).
/// </summary>
public class CaseAlert
{
    public long CaseId { get; set; }
    public Case Case { get; set; } = null!;
    public CaseAlertKind Kind { get; set; }
    public DateTimeOffset SentAt { get; set; }
}

/// <summary>
/// F5: the technician asks to hand the job to an outside party (photos: CaseImages kind Assessment) and / or the staff
/// hands it over. A second request is a new row. A hand-over nobody asked for has no description, reason or requester.
/// </summary>
public class CaseOutsideRequest : AuditableEntity
{
    public long CaseId { get; set; }
    public Case Case { get; set; } = null!;

    /// <summary>Empty for a hand-over without a request, and for old rows whose author is not known.</summary>
    public long? RequestedById { get; set; }
    public Technician? RequestedBy { get; set; }
    public string? Description { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset? RequestedAt { get; set; }

    /// <summary>HandedOverAt is the ERD's Cases.TimeOutsourced. Empty while the staff has not handed the job over.</summary>
    public long? HandedOverById { get; set; }
    public Staff? HandedOverBy { get; set; }
    public DateTimeOffset? HandedOverAt { get; set; }
}

/// <summary>
/// The customer says a closed case is still not fixed (within 7 days of closing). Open until the staff reopens the case or
/// declines the report; a case has one open report at most.
/// </summary>
public class CaseNotFixedReport : Entity
{
    public long CaseId { get; set; }
    public Case Case { get; set; } = null!;
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset ReportedAt { get; set; }

    /// <summary>The staff's answer, what they wrote with it, who and when. All empty = open.</summary>
    public NotFixedAnswer? Answer { get; set; }
    public string? AnswerNote { get; set; }
    public long? AnsweredById { get; set; }
    public Staff? AnsweredBy { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
}

/// <summary>F4 step ⑫: the post-incident report, optional, written by the staff after closing (K08); may be rewritten.</summary>
public class IncidentReport
{
    public long CaseId { get; set; }
    public Case Case { get; set; } = null!;
    public string Damage { get; set; } = string.Empty;
    public string Lessons { get; set; } = string.Empty;
    public IncidentFollowUp FollowUp { get; set; }

    /// <summary>Who wrote it last. Empty for a report older than this table: the author was not kept.</summary>
    public long? ReportedById { get; set; }
    public Staff? ReportedBy { get; set; }
    public DateTimeOffset ReportedAt { get; set; }
}

/// <summary>The customer's rating, once per case.</summary>
public class CaseRating
{
    public long CaseId { get; set; }
    public Case Case { get; set; } = null!;
    public int Stars { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset RatedAt { get; set; }
}
