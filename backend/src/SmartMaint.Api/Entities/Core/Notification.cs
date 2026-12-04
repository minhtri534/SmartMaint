using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;

namespace SmartMaint.Api.Entities.Core;

/// <summary>
/// ERD: Notifications(ID, UserID, Details, TimeSent). In-app only. As drawn in the ERD there is no "read" flag.
/// </summary>
public class Notification : Entity
{
    public long UserId { get; set; }
    public Account User { get; set; } = null!;

    public string Details { get; set; } = string.Empty;

    /// <summary>
    /// NOT IN ERD v5 (ERD review #12): the case it is about (a click opens it). Empty for plans and change lists, and on old
    /// rows whose text names no case.
    /// </summary>
    public long? CaseId { get; set; }
    public Case? Case { get; set; }

    /// <summary>ERD: TimeSent.</summary>
    public DateTimeOffset SentAt { get; set; }
}
