using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;

namespace SmartMaint.Api.Modules.Cases;

/// <summary>Entity -> DTO, by hand (B6). The case must be loaded with the includes of CaseService.WithRefs.</summary>
internal static class CaseMapper
{
    public static CaseSummaryResponse ToSummary(Case c) => new(
        c.Id,
        Case.CodeOf(c.Id),
        c.Title,
        c.Status,
        c.Priority.Code,
        ServiceTypeName(c.Category),
        ToLocation(c),
        ToPersonOrNull(c.Customer),
        ToPersonOrNull(c.Staff),
        ToPersonOrNull(c.Technician),
        c.SubmittedAt,
        c.DueAt,
        SlaStartedAt(c),
        c.CompletedAt,
        IsEmergencyFlow(c),
        c.IsPreventive,
        ToEmergency(c),
        c.Status == CaseStatus.OnHold ? c.HoldReason : null,
        c.PlannedStartAt,
        c.PlannedEndAt,
        ExpectedDueAt(c),
        c.CategoryId,
        ToAsset(c),
        DuplicateOf(c));

    /// <summary>
    /// Needs Images, History(ChangedBy), Rejections(Technician), Asset, NextCase and the sheets (WithSheets) loaded too.
    /// <paramref name="photoUrls"/> maps CaseImages.Image (storage path) to a URL the browser can open.
    /// <paramref name="showWork"/> false (the customer, meeting 07/11): no costs, tasks or assessment; and (03/12) no
    /// post-incident report, no outside-party photos or request text, no technician declines (the fields stay, empty).
    /// </summary>
    public static CaseDetailResponse ToDetail(
        Case c,
        IReadOnlyList<CaseAction> allowedActions,
        IReadOnlyDictionary<string, string> photoUrls,
        bool showWork,
        DetailExtras extras)
    {
        var history = c.History.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).ToList();
        return new CaseDetailResponse(
            c.Id,
            Case.CodeOf(c.Id),
            c.Title,
            c.Status,
            c.Priority.Code,
            ServiceTypeName(c.Category),
            ToLocation(c),
            ToPersonOrNull(c.Customer),
            ToPersonOrNull(c.Staff),
            ToPersonOrNull(c.Technician),
            c.SubmittedAt,
            c.DueAt,
            SlaStartedAt(c),
            c.CompletedAt,
            IsEmergencyFlow(c),
            c.IsPreventive,
            ToEmergency(c),
            c.Status == CaseStatus.OnHold ? c.HoldReason : null,
            c.PlannedStartAt,
            c.PlannedEndAt,
            ExpectedDueAt(c),
            DuplicateOf(c),
            c.Description,
            c.CategoryId,
            ToAsset(c),
            c.PreviousCaseId is { } previous ? ToRef(previous) : null,
            c.Followers.OrderBy(f => f.AddedAt).Select(f => ToPerson(f.Customer)).ToList(),
            c.Images
                .OrderBy(i => i.Id)
                .Where(i => photoUrls.ContainsKey(i.Image) && (showWork || i.Kind == CaseImageKind.Report))
                .Select(i => new PhotoResponse(i.Id, photoUrls[i.Image], i.Kind))
                .ToList(),
            // The ERD keeps only the new status; the previous one is the row before.
            history
                .Select((h, i) => new StatusChangeResponse(
                    h.ChangedAt, i == 0 ? null : history[i - 1].NewStatus, h.NewStatus, ToPerson(h.ChangedBy),
                    showWork ? h.Reason : CustomerReason(h, i == 0 ? null : history[i - 1].NewStatus)))
                .ToList(),
            c.Rejections
                .Where(_ => showWork)
                .OrderBy(r => r.RejectedAt)
                .Select(r => new RejectionResponse(ToPerson(r.Technician), r.RejectedAt, r.Reason))
                .ToList(),
            c.Rating is { } rating ? new RatingResponse(rating.Stars, rating.Comment, rating.RatedAt) : null,
            c.Status == CaseStatus.OnHold && c.HoldReason is { } reason ? new HoldResponse(reason) : null,
            showWork
                ? c.Costs.OrderBy(x => x.Id).Select(x => new CostResponse(
                    x.Id, x.Name, x.Description, x.Amount, x.ReceiptCode,
                    x.ReceiptImage is { } receipt && photoUrls.TryGetValue(receipt, out var receiptUrl) ? receiptUrl : null,
                    x.AddedById, x.Kind)).ToList()
                : null,
            showWork && c.Costs.Count > 0 ? c.Costs.Sum(x => x.Amount) : null,
            showWork ? c.ActualCompletionHours : null,
            showWork ? c.ClockStartedAt : null,
            c.OpenNotFixedReport is { } notFixed ? new NotFixedResponse(notFixed.Reason, notFixed.ReportedAt) : null,
            c.TriggerWorkOrder?.TriggerId,
            c.Tasks.Where(_ => showWork).OrderBy(t => t.Id).Select(t => new CaseTaskResponse(
                t.Id, t.Name, t.Description, t.Status,
                t.Notes.OrderBy(n => n.Id).Select(n => new TaskNoteResponse(n.Note, n.CreatedAt)).ToList(),
                t.Images.OrderBy(i => i.Id).Where(i => photoUrls.ContainsKey(i.Image))
                    .Select(i => new TaskPhotoResponse(i.Id, photoUrls[i.Image], i.Notes)).ToList(),
                t.RepairCaseId, t.RepairCaseId is { } r ? Case.CodeOf(r) : null, t.DoneBy, t.DoneAt)).ToList(),
            extras.MergedCaseIds.Select(ToRef).ToList(),
            showWork && c.IncidentReport is { } report
                ? new IncidentReportResponse(report.Damage, report.Lessons, report.FollowUp, report.ReportedAt)
                : null,
            // Meeting 07/11: the latest request for an outside party (description, reason).
            showWork && c.LatestOutsideRequest is { RequestedAt: { } askedAt } asked
                ? new AssessmentResponse(asked.Description ?? string.Empty, asked.Reason ?? string.Empty, askedAt)
                : null,
            [],
            extras.DecisionInfo,
            c.NextCase is { } next ? ToRef(next.Id) : null,
            extras.StatusChanges,
            allowedActions);
    }

    /// <summary>
    /// The reason of a history row as the customer reads it (03/12): the outside-party request keeps only its tag, a
    /// technician's decline of a reopened case (Reopened -> Approved, written by the technician) shows no reason.
    /// </summary>
    private static string? CustomerReason(CaseStatusHistory h, CaseStatus? previous) => h switch
    {
        { EventType: CaseEventType.OutsideRequested } => CaseHistoryTags.NeedsDecision,
        { NewStatus: CaseStatus.Approved, ChangedBy: Technician } when previous == CaseStatus.Reopened => null,
        _ => h.Reason,
    };

    /// <summary>What GetAsync loads besides the case itself.</summary>
    public sealed record DetailExtras(
        IReadOnlyList<long> MergedCaseIds,
        DecisionInfoResponse? DecisionInfo,
        IReadOnlyList<EditStatusChange> StatusChanges);

    /// <summary>
    /// In F4 = emergency urgency AND the 24/7 clock started (EmergencyAt). A customer who chooses "Emergency" waits in
    /// Pending until the staff approve it (meeting note 18/11).
    /// </summary>
    public static bool IsEmergencyFlow(Case c) => c.Priority.Code == CasePriority.Emergency && c.EmergencyAt is not null;

    /// <summary>
    /// Before the work starts: planned start + the urgency's SLA hours (meeting note 18/11). It only informs; the real
    /// deadline (DueAt) is set when the technician starts, and only that one can be overdue.
    /// </summary>
    private static DateTimeOffset? ExpectedDueAt(Case c) =>
        c.DueAt is null && c.PlannedStartAt is { } start ? start.AddHours(c.Priority.SlaHours) : null;

    /// <summary>F4 runs its clock from when the case became an emergency; F3 from when the technician started.</summary>
    private static DateTimeOffset? SlaStartedAt(Case c) => c.EmergencyAt ?? c.StartedAt;

    private static EmergencyResponse? ToEmergency(Case c) => c.EmergencyAt is { } since
        ? new EmergencyResponse(since, c.AcknowledgedAt, c.MergedIntoCaseId is { } m ? ToRef(m) : null)
        : null;

    private static AssetResponse? ToAsset(Case c) => c.Asset is not { } a
        ? null
        : new AssetResponse(a.Id, a.Name, a.RoomId, a.TypeId, a.Type.Name, a.Type.Category.CategoryName, a.Quantity,
            c.AffectedQuantity);

    /// <summary>A request rejected because it repeats another case: it can be opened, but no figure counts it.</summary>
    private static CaseRefResponse? DuplicateOf(Case c) =>
        c.Status == CaseStatus.Rejected && c.MergedIntoCaseId is { } target ? ToRef(target) : null;

    private static CaseRefResponse ToRef(long id) => new(id, Case.CodeOf(id));

    public static string ServiceTypeName(CaseCategory category) => $"{category.GroupName} · {category.Name}";

    private static PersonResponse ToPerson(Account account) => new(account.Id, account.FullName);

    private static PersonResponse? ToPersonOrNull(Account? account) => account is null ? null : ToPerson(account);

    private static LocationResponse ToLocation(Case c) => new(
        c.Room.Floor.BuildingId, c.Room.Floor.Building.Name, c.Room.Floor.DisplayName, c.RoomId, c.Room.RoomNumber);
}
