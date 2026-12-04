namespace SmartMaint.Api.Modules.Cases;

/// <summary>
/// How the reason of some history rows starts (CaseStatusHistory.Reason), as the screens show it. What such a row is
/// comes from its EventType, not from these words.
/// </summary>
public static class CaseHistoryTags
{
    /// <summary>O09: the staff moved the deadline.</summary>
    public const string DeadlineMoved = "Deadline moved";

    /// <summary>K04: an emergency went back to F3.</summary>
    public const string NotAnEmergency = "Not an emergency";

    /// <summary>F5 step ②: the technician asked for the staff's decision (the hold starts here).</summary>
    public const string NeedsDecision = "Needs the staff's decision";

    /// <summary>F5: the staff handed the job to an outside party (a hold may start here too).</summary>
    public const string HandedOver = "Handed to an outside party";
}
