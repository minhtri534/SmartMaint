using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Analytics.Dtos;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Maintenance.Dtos;

namespace SmartMaint.Api.Modules.Analytics;

/// <summary>
/// F6 numbers (ANA-01..04, MGR-01, OFF-01), one definition for every screen. Computed on request from the cases of
/// the caller's buildings: the data of a building team is small. Move to SQL views if it grows.
/// Not counted in the KPIs (N5): duplicates (merged into another case); rejected and cancelled cases are only counted.
/// Preventive work orders (F2) have their own block. A job given to another technician goes on in a new case: the chain
/// counts as one job, by its last case (audit 22/12); the hours and costs of the earlier cases still count.
/// </summary>
internal sealed partial class AnalyticsService(AppDbContext db, ICurrentUser currentUser, IBuildingScope scope, TimeProvider clock)
    : IAnalyticsService
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    private const int FewCases = 5;

    /// <summary>An open incident older than this counts as aged in the backlog (council 21/12).</summary>
    private const int AgedAfterDays = 7;

    private static readonly CaseStatus[] Open =
    [
        CaseStatus.Approved, CaseStatus.Accepted, CaseStatus.InProgress, CaseStatus.OnHold,
        CaseStatus.Reopened,
    ];

    private static readonly CaseStatus[] Final = [CaseStatus.Closed, CaseStatus.Rejected, CaseStatus.Cancelled];

    // ----- ANA-01 ---------------------------------------------------------------------------------------------

    public async Task<OverviewResponse> OverviewAsync(AnalyticsQuery query, CancellationToken cancellationToken)
    {
        var (period, from, to) = Resolve(query);
        var cases = await LoadAsync(query.BuildingId, cancellationToken);
        var now = clock.GetUtcNow();
        var incidents = cases.Where(IsIncident).ToList();

        var emergencies = cases.Where(c => c.EmergencyAt >= from && c.EmergencyAt < to && c.TriggerWorkOrderId == null).ToList();
        var counted = emergencies.Where(IsCounted).ToList();
        var emergency = new EmergencyStats(
            counted.Count,
            Average(counted.Select(AcknowledgeMinutes).Where(m => m != null).Select(m => m!.Value)),
            Average(counted.Where(c => c.CompletedAt != null).Select(c => (c.CompletedAt!.Value - c.EmergencyAt!.Value).TotalHours)),
            cases.Sum(c => c.History.Count(h => In(h.ChangedAt, from, to) && h.EventType == CaseEventType.NotAnEmergency)),
            emergencies.Count(c => c.MergedIntoCaseId != null));

        var due = cases.Where(c => c.TriggerWorkOrderId != null && IsCounted(c) && c.DueAt >= from && c.DueAt < to && c.DueAt < now
                                   && c.Status != CaseStatus.Cancelled).ToList();
        var inspected = due.Where(c => c.CompletedAt != null).ToList();
        var preventive = new PreventiveStats(
            due.Count,
            due.Count(MetDeadline),
            Rate(due.Count(MetDeadline), due.Count),
            inspected.Count,
            Rate(inspected.Count(c => c.Tasks.All(t => t.Status != CaseTaskStatus.Fail)), inspected.Count));

        var buildings = cases
            .GroupBy(c => (c.Room.Floor.BuildingId, c.Room.Floor.Building.Name))
            .Select(g =>
            {
                var list = g.Where(IsIncident).ToList();
                // Open now = every piece of work not finished yet (pending → waiting for verification), merged
                // reports aside; overdue = still to be done (not reported done) and past its deadline.
                var openNow = g.Where(c => c.MergedIntoCaseId == null && !Final.Contains(c.Status)).ToList();
                return new BuildingRow(
                    g.Key.BuildingId, g.Key.Name,
                    list.Count(c => In(c.SubmittedAt, from, to)),
                    list.Count(c => In(c.CompletedAt, from, to)),
                    OnTime(list, from, to, now, c => c.DueAt),
                    openNow.Count,
                    openNow.Count(c => c.Status != CaseStatus.Completed && c.DueAt < now));
            })
            .OrderBy(b => b.Name)
            .ToList();

        var open = cases.Where(c => c.MergedIntoCaseId == null && !Final.Contains(c.Status)).ToList();
        var backlog = new BacklogStats(
            open.Count,
            open.Count(c => c.Status != CaseStatus.Completed && c.DueAt < now),
            open.Count(c => c.TriggerWorkOrderId == null && now - c.SubmittedAt > TimeSpan.FromDays(AgedAfterDays)));

        // Planned vs reactive and the cost: every work order completed in the period (duplicates aside). The cost adds
        // what the earlier cases of a reassigned job cost.
        var finished = cases.Where(c => IsCounted(c) && In(c.CompletedAt, from, to)).ToList();
        var mix = new WorkMix(
            finished.Count(c => WorkKindOf(c) == WorkKind.Preventive),
            finished.Count(c => WorkKindOf(c) == WorkKind.Incident),
            finished.Count(c => WorkKindOf(c) == WorkKind.Emergency));
        var isManager = currentUser.Role == UserRole.Manager;
        var cost = cases.Where(c => c.MergedIntoCaseId == null && In(c.CompletedAt, from, to)).Sum(c => c.Costs.Sum(x => x.Amount));

        return new OverviewResponse(
            period,
            Kpis(incidents, from, to, now),
            emergency,
            preventive,
            HoldTime(cases, from, to, now),
            Weekly(incidents, period),
            buildings,
            backlog,
            mix,
            Rate(mix.Preventive, finished.Count),
            isManager ? cost : null,
            isManager && finished.Count > 0 ? Math.Round(cost / finished.Count, 0) : null);
    }

    private enum WorkKind
    {
        Preventive,
        Incident,
        Emergency,
    }

    /// <summary>A plan's work order, an emergency, or an incident (a repair case from a failed checklist item is one).</summary>
    private static WorkKind WorkKindOf(Case c) =>
        c.TriggerWorkOrderId != null ? WorkKind.Preventive : c.EmergencyAt != null ? WorkKind.Emergency : WorkKind.Incident;

    /// <summary>
    /// Council 21/12: fixed the first time = never reopened, and no "not fixed" report the staff accepted or still have to
    /// answer (a declined one means it was fine). Of the cases given; null when none.
    /// </summary>
    private static double? FirstTimeFix(IReadOnlyCollection<Case> done) =>
        Rate(done.Count(c => !WasReopened(c)
                             && !Chain(c).Any(x => x.NotFixedReports.Any(r => r.Answer != NotFixedAnswer.Declined))), done.Count);

    private KpiSet Kpis(List<Case> incidents, DateTimeOffset from, DateTimeOffset to, DateTimeOffset now)
    {
        var reported = incidents.Where(c => In(c.SubmittedAt, from, to)).ToList();
        var done = incidents.Where(c => In(c.CompletedAt, from, to)).ToList();
        var rated = incidents.Where(c => In(c.Rating?.RatedAt, from, to)).ToList();

        return new KpiSet(
            reported.Count,
            reported.Count(c => c.Status == CaseStatus.Rejected),
            reported.Count(c => c.Status == CaseStatus.Cancelled),
            done.Count,
            Average(reported.Select(FirstResponseMinutes).Where(m => m != null).Select(m => m!.Value)),
            Average(done.Where(c => WorkStart(c) != null).Select(c => (c.CompletedAt!.Value - WorkStart(c)!.Value).TotalHours)),
            OnTime(incidents, from, to, now, c => c.DueAt),
            Rate(done.Count(WasReopened), done.Count),
            currentUser.Role == UserRole.Manager ? Average(rated.Select(c => (double)c.Rating!.Stars)) : null,
            currentUser.Role == UserRole.Manager ? rated.Count : 0,
            incidents.Sum(c => Chain(c).Sum(x => x.Rejections.Count(r => In(r.RejectedAt, from, to)))),
            FirstTimeFix(done));
    }

    /// <summary>Where the resolution time starts: the start of work, or when the case became an emergency (the SLA clock).</summary>
    private static DateTimeOffset? WorkStart(Case c) => c.EmergencyAt ?? c.StartedAt;

    /// <summary>
    /// A reported request: report → the staff's first decision (approve / reject), emergencies too. A case the staff or a
    /// checklist made as an emergency: the emergency clock → acknowledged.
    /// </summary>
    private static double? FirstResponseMinutes(Case c) =>
        FirstDecisionRow(c) is { } decision ? (decision.ChangedAt - c.SubmittedAt).TotalMinutes
        : WasRequested(c) || c.EmergencyAt is null ? null
        : AcknowledgeMinutes(c);

    /// <summary>
    /// How long an emergency waited for the staff. Approving the customer's emergency request also acknowledges it: then
    /// it waited since the report. A later reopen restarts the clock after that moment: nothing to measure again.
    /// </summary>
    private static double? AcknowledgeMinutes(Case c)
    {
        if (c.AcknowledgedAt is not { } acknowledged || c.EmergencyAt is not { } since)
        {
            return null;
        }

        var from = FirstDecisionRow(c)?.ChangedAt == acknowledged ? c.SubmittedAt : since;
        return acknowledged < from ? null : (acknowledged - from).TotalMinutes;
    }

    /// <summary>The job began as a request (Pending) of a customer.</summary>
    private static bool WasRequested(Case c) => InOrder(Chain(c).Last()).FirstOrDefault()?.NewStatus == CaseStatus.Pending;

    /// <summary>The first approve / reject of a reported request; null when it is not reviewed yet or was never one.</summary>
    private static CaseStatusHistory? FirstDecisionRow(Case c) =>
        WasRequested(c)
            ? InOrder(Chain(c).Last()).FirstOrDefault(h => h.NewStatus is CaseStatus.Approved or CaseStatus.Rejected)
            : null;

    private static IEnumerable<CaseStatusHistory> InOrder(Case c) => c.History.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id);

    /// <summary>
    /// Share of deadlines met (17/11, Leader: "100% on time" next to 3 cases past the deadline was wrong). Counted:
    /// the cases reported done in the period (met when done by the deadline) and the cases still not done whose
    /// deadline already passed inside the period (missed, even though the work goes on). Null when none counts.
    /// </summary>
    private static double? OnTime(
        IEnumerable<Case> cases, DateTimeOffset from, DateTimeOffset to, DateTimeOffset now, Func<Case, DateTimeOffset?> dueOf)
    {
        int met = 0, counted = 0;
        foreach (var c in cases)
        {
            if (dueOf(c) is not { } due)
            {
                continue;
            }

            if (In(c.CompletedAt, from, to))
            {
                counted++;
                met += c.CompletedAt <= due && !c.MissedDeadlineBefore ? 1 : 0;
            }
            else if (c.CompletedAt == null && !Final.Contains(c.Status) && due < now && In(due, from, to))
            {
                counted++;
            }
        }

        return Rate(met, counted);
    }

    private static List<HoldTimeRow> HoldTime(List<Case> cases, DateTimeOffset from, DateTimeOffset to, DateTimeOffset now)
    {
        var holds = new List<(string Reason, double Hours)>();
        foreach (var c in cases)
        {
            var history = c.History.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).ToList();
            for (var i = 0; i < history.Count; i++)
            {
                var h = history[i];
                var entering = h.NewStatus == CaseStatus.OnHold && (i == 0 || history[i - 1].NewStatus != CaseStatus.OnHold);
                if (!entering || !In(h.ChangedAt, from, to))
                {
                    continue;
                }

                var end = history.Skip(i + 1).FirstOrDefault(x => x.NewStatus != CaseStatus.OnHold)?.ChangedAt ?? now;
                holds.Add((HoldGroup(h.EventType), (end - h.ChangedAt).TotalHours));
            }
        }

        return holds.GroupBy(x => x.Reason)
            .Select(g => new HoldTimeRow(g.Key, g.Count(), Math.Round(g.Sum(x => x.Hours), 1), Math.Round(g.Average(x => x.Hours), 1)))
            .OrderByDescending(r => r.TotalHours)
            .ToList();
    }

    /// <summary>
    /// A hold waits for the staff's decision and / or an outside party (one group: handing over a case that already waits
    /// adds no history row), or the technician simply paused the work (meeting 07/11: no reason asked).
    /// </summary>
    private static string HoldGroup(CaseEventType type) =>
        type is CaseEventType.OutsideRequested or CaseEventType.HandedOver
            ? "Staff decision / outside party"
            : "Paused by the technician";

    /// <summary>
    /// Requests that came in and requests that went out (done, rejected or cancelled) per week from Monday; the first and
    /// the last week are cut to the period, so the totals match its other figures.
    /// </summary>
    private static List<WeekPoint> Weekly(List<Case> incidents, PeriodResponse period) =>
        Buckets(period, ChartStep.Week)
            .Select(w => new WeekPoint(
                w.Start,
                incidents.Count(c => In(c.SubmittedAt, w.From, w.To)),
                incidents.Count(c => In(FinishedAt(c), w.From, w.To))))
            .ToList();

    // ----- ANA-02 ---------------------------------------------------------------------------------------------

    public async Task<IReadOnlyList<TechnicianRow>> TechniciansAsync(AnalyticsQuery query, CancellationToken cancellationToken)
    {
        var (_, from, to) = Resolve(query);
        var cases = await LoadAsync(query.BuildingId, cancellationToken);
        var now = clock.GetUtcNow();
        var work = cases.Where(c => c.MergedIntoCaseId == null).ToList();
        var technicians = await db.Technicians.AsNoTracking()
            .Where(t => t.Status == UserStatus.Active)
            .Select(t => new { t.Id, t.FullName })
            .ToListAsync(cancellationToken);

        return technicians
            .Select(t =>
            {
                // Hours count for whoever worked them; the job itself for the technician who finished it.
                var worked = work.Where(c => c.AssignedTechnicianId == t.Id && In(c.CompletedAt, from, to)).ToList();
                var done = worked.Where(IsCounted).ToList();
                var declines = work
                    .SelectMany(c => c.Rejections.Where(r => r.TechnicianId == t.Id && In(r.RejectedAt, from, to))
                        .Select(r => new DeclineItem(r.RejectedAt, c.Id, Case.CodeOf(c.Id), c.Title, r.Reason)))
                    .OrderByDescending(d => d.At).ThenByDescending(d => d.CaseId).ToList();
                var rated = done.Where(c => c.Rating != null).ToList();
                return new TechnicianRow(
                    new PersonRef(t.Id, t.FullName),
                    done.Count,
                    Average(done.Where(c => c.ActualCompletionHours != null).Select(c => (double)c.ActualCompletionHours!.Value)),
                    OnTime(work.Where(c => IsCounted(c) && c.AssignedTechnicianId == t.Id), from, to, now, c => c.DueAt),
                    Rate(done.Count(WasReopened), done.Count),
                    Average(rated.Select(c => (double)c.Rating!.Stars)),
                    worked.Sum(c => c.ActualCompletionHours ?? 0),
                    work.Count(c => c.AssignedTechnicianId == t.Id && Open.Contains(c.Status) && c.Status != CaseStatus.Approved),
                    declines.Count,
                    declines,
                    done.Count < FewCases,
                    FirstTimeFix(done.Where(IsIncident).ToList()));
            })
            .Where(r => r.Completed > 0 || r.OpenNow > 0 || r.Declines > 0 || r.LaborHours > 0)
            .OrderByDescending(r => r.Completed)
            .ToList();
    }

    // ----- ANA-03 ---------------------------------------------------------------------------------------------

    public async Task<FailuresResponse> FailuresAsync(AnalyticsQuery query, CancellationToken cancellationToken)
    {
        var (period, from, to) = Resolve(query);
        var cases = await LoadAsync(query.BuildingId, cancellationToken);
        var reported = cases.Where(c => IsIncident(c) && In(c.SubmittedAt, from, to)
                                        && c.Status is not (CaseStatus.Rejected or CaseStatus.Cancelled)).ToList();
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.ToOffset(Vietnam).DateTime);

        // AsNoTracking gives each case its own copy of the category / asset: group by id, not by object.
        var byType = reported.GroupBy(c => c.CategoryId)
            .Select(g => new ServiceTypeRow(
                g.Key, CaseMapper.ServiceTypeName(g.First().Category), g.Count(),
                Average(g.Where(c => c.CompletedAt != null && WorkStart(c) != null)
                    .Select(c => (c.CompletedAt!.Value - WorkStart(c)!.Value).TotalHours))))
            .OrderByDescending(r => r.Cases).ToList();
        var byAssetType = reported.GroupBy(c => c.Asset?.Type.Name ?? "No asset")
            .Select(g => new GroupRow(g.Key, g.Count())).OrderByDescending(r => r.Cases).ToList();

        var last30 = now.AddDays(-30);
        var assets = reported.Where(c => c.Asset != null).GroupBy(c => c.AssetId!.Value)
            .Select(g =>
            {
                var a = g.First().Asset!;
                return new ProblemAssetRow(
                    a.Id, a.Name, $"{g.First().Room.Floor.Building.Name} · {g.First().Room.RoomNumber}", a.Type.Name,
                    g.Count(),
                    cases.Count(c => IsIncident(c) && c.AssetId == a.Id && c.SubmittedAt >= last30
                                     && c.Status is not (CaseStatus.Rejected or CaseStatus.Cancelled)),
                    a.WarrantyEndDate >= today,
                    MtbfDays(cases.Where(c => IsIncident(c) && c.AssetId == a.Id
                                              && c.Status is not (CaseStatus.Rejected or CaseStatus.Cancelled))
                        .Select(c => c.SubmittedAt)));
            })
            .OrderByDescending(r => r.Repairs).ThenByDescending(r => r.RepairsLast30Days)
            .ThenBy(r => r.MtbfDays ?? double.MaxValue)
            .Take(10)
            .ToList();

        return new FailuresResponse(period, byType, byAssetType, assets);
    }

    /// <summary>
    /// Mean days between failures (council 21/12): from the first report to the last, over the gaps between them.
    /// No run hours are recorded, so calendar days are the honest version for building assets. Null under 2 reports.
    /// </summary>
    internal static double? MtbfDays(IEnumerable<DateTimeOffset> reportedAt)
    {
        var days = reportedAt.OrderBy(d => d).ToList();
        return days.Count < 2 ? null : Math.Round((days[^1] - days[0]).TotalDays / (days.Count - 1), 1);
    }

    // ----- "Needs attention" (F6 step ④) -----------------------------------------------------------------------

    public async Task<IReadOnlyList<AttentionItem>> AttentionAsync(long? buildingId, CancellationToken cancellationToken)
    {
        var cases = await LoadAsync(buildingId, cancellationToken);
        var now = clock.GetUtcNow();
        var items = new List<AttentionItem>();

        foreach (var c in cases.Where(c => Open.Contains(c.Status) && c.MergedIntoCaseId == null))
        {
            var code = Case.CodeOf(c.Id);
            if (c.TriggerWorkOrderId is not null && c.DueAt < now)
            {
                items.Add(new AttentionItem(AttentionKind.PreventiveOverdue,
                    $"Preventive work order {code} \"{c.Title}\" is past its due day.",
                    c.Id, code, c.AssetId, c.TriggerWorkOrder?.TriggerId, null, c.DueAt));
            }
            else if (c.DueAt is { } due && due < now)
            {
                var late = now - due;
                items.Add(new AttentionItem(AttentionKind.OverdueCase,
                    $"{code} \"{c.Title}\" is overdue by {(late.TotalHours < 1 ? $"{(int)late.TotalMinutes} min" : $"{(int)late.TotalHours} h")}.",
                    c.Id, code, c.AssetId, null, null, due));
            }

            if (c.Status == CaseStatus.Approved && c.AssignedTechnicianId == null && c.Rejections.Count > 0)
            {
                var declined = c.Rejections.Max(r => r.RejectedAt);
                items.Add(new AttentionItem(AttentionKind.NoTechnician,
                    $"{code} \"{c.Title}\" has no technician since it was declined.", c.Id, code, c.AssetId, null, null, declined));
            }

            if (c.EmergencyAt is { } emergency && c.AcknowledgedAt == null)
            {
                items.Add(new AttentionItem(AttentionKind.EmergencyNotAcknowledged,
                    $"Emergency {code} \"{c.Title}\" is not acknowledged yet.", c.Id, code, c.AssetId, null, null, emergency));
            }

            if (c.Status == CaseStatus.OnHold && HoldSince(c) is { } since && since < now.AddDays(-3))
            {
                items.Add(new AttentionItem(AttentionKind.LongHold,
                    $"{code} \"{c.Title}\" has been on hold for {(int)(now - since).TotalDays} days.", c.Id, code, c.AssetId, null, null, since));
            }

            var moves = c.History.Count(h => h.EventType == CaseEventType.DeadlineMoved);
            if (moves >= 2)
            {
                items.Add(new AttentionItem(AttentionKind.ExtendedTwice,
                    $"The deadline of {code} \"{c.Title}\" moved {moves} times.", c.Id, code, c.AssetId, null, null,
                    c.History.Where(h => h.EventType == CaseEventType.DeadlineMoved).Max(h => h.ChangedAt)));
            }
        }

        // 03/12: a customer's Emergency request still not reviewed (Pending) after the staff were reminded (10 min).
        foreach (var c in cases.Where(c => c.Status == CaseStatus.Pending && c.Priority.Code == CasePriority.Emergency
                                           && now - c.SubmittedAt >= EmergencyWatch.PendingStaffAfter))
        {
            var code = Case.CodeOf(c.Id);
            items.Add(new AttentionItem(AttentionKind.EmergencyNotAcknowledged,
                $"Emergency request {code} \"{c.Title}\" is not reviewed yet.", c.Id, code, c.AssetId, null, null, c.SubmittedAt));
        }

        foreach (var c in cases.Where(c => c.Status == CaseStatus.Closed && c.OpenNotFixedReport != null))
        {
            var code = Case.CodeOf(c.Id);
            items.Add(new AttentionItem(AttentionKind.NotFixedReport,
                $"The customer says {code} \"{c.Title}\" is still not fixed.", c.Id, code, c.AssetId, null, null, c.OpenNotFixedReport!.ReportedAt));
        }

        var month = now.AddDays(-30);
        foreach (var g in cases.Where(c => IsIncident(c) && c.Asset != null && c.SubmittedAt >= month
                                           && c.Status is not (CaseStatus.Rejected or CaseStatus.Cancelled))
                     .GroupBy(c => c.AssetId!.Value).Where(g => g.Count() >= AssetRepairStats.FrequentFailureThreshold))
        {
            items.Add(new AttentionItem(AttentionKind.FrequentFailure,
                $"\"{g.First().Asset!.Name}\" was repaired {g.Count()} times in 30 days.", null, null, g.Key, null, null,
                g.Max(c => c.SubmittedAt)));
        }

        var week = now.AddDays(-7);
        foreach (var g in cases.SelectMany(c => c.Rejections).Where(r => r.RejectedAt >= week)
                     .GroupBy(r => r.TechnicianId).Where(g => g.Count() >= 3))
        {
            items.Add(new AttentionItem(AttentionKind.TechnicianDeclines,
                $"{g.First().Technician.FullName} declined {g.Count()} jobs in 7 days.", null, null, null, null, g.Key,
                g.Max(r => r.RejectedAt)));
        }

        // Meeting note 18/11: the newest problem first, so the home's first lines are the latest.
        return items.OrderByDescending(i => i.Since ?? DateTimeOffset.MinValue).ThenBy(i => i.Kind).ToList();
    }

    /// <summary>When the current hold started: the first On Hold row after the last row with another status.</summary>
    private static DateTimeOffset? HoldSince(Case c)
    {
        var history = c.History.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).ToList();
        var lastOther = history.FindLastIndex(h => h.NewStatus != CaseStatus.OnHold);
        return history.Skip(lastOther + 1).FirstOrDefault(h => h.NewStatus == CaseStatus.OnHold)?.ChangedAt;
    }

    // ----- helpers ----------------------------------------------------------------------------------------------

    /// <summary>The period in local dates and its UTC bounds [from, to).</summary>
    private (PeriodResponse Period, DateTimeOffset From, DateTimeOffset To) Resolve(AnalyticsQuery query)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(Vietnam).DateTime);
        var to = query.To ?? today;
        var from = query.From ?? to.AddMonths(-1);
        return (new PeriodResponse(from, to), Start(from), Start(to.AddDays(1)));
    }

    private static DateTimeOffset Start(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Vietnam).ToUniversalTime();

    /// <summary>The cases of the caller's buildings (one building when asked and allowed), with what F6 reads.</summary>
    private async Task<List<Case>> LoadAsync(long? buildingId, CancellationToken cancellationToken)
    {
        var buildingIds = await scope.GetBuildingIdsAsync(cancellationToken) ?? [];
        if (buildingId is { } only)
        {
            buildingIds = buildingIds.Contains(only) ? [only] : throw AnalyticsErrors.BuildingNotAllowed();
        }

        var cases = await db.Cases.AsNoTracking()
            .Where(c => buildingIds.Contains(c.Room.Floor.BuildingId))
            .Include(c => c.Room).ThenInclude(r => r.Floor).ThenInclude(f => f.Building)
            .Include(c => c.Priority)
            .Include(c => c.Category)
            .Include(c => c.Technician)
            .Include(c => c.Asset).ThenInclude(a => a!.Type)
            .Include(c => c.TriggerWorkOrder)
            .Include(c => c.Rating)
            .Include(c => c.NotFixedReports)
            .Include(c => c.History).ThenInclude(h => h.ChangedBy)
            .Include(c => c.Costs)
            .Include(c => c.Rejections).ThenInclude(r => r.Technician)
            .Include(c => c.Tasks)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        // Link the cases of a reassigned job to each other (they are always in the same room, so both are here).
        var byId = cases.ToDictionary(c => c.Id);
        foreach (var c in cases)
        {
            if (c.PreviousCaseId is { } previousId && byId.TryGetValue(previousId, out var previous))
            {
                c.PreviousCase = previous;
                previous.NextCase = c;
            }
        }

        return cases;
    }

    /// <summary>One job, once: not a duplicate, and not a case that went on in a new one with another technician.</summary>
    private static bool IsCounted(Case c) => c.MergedIntoCaseId == null && c.NextCase == null;

    private static bool IsIncident(Case c) => c.TriggerWorkOrderId == null && IsCounted(c);

    /// <summary>The case and the ones it continues, newest first.</summary>
    private static IEnumerable<Case> Chain(Case c)
    {
        for (var x = c; x is not null; x = x.PreviousCase)
        {
            yield return x;
        }
    }

    private static bool WasReopened(Case c) => Chain(c).Any(x => x.History.Any(h => h.NewStatus == CaseStatus.Reopened));

    /// <summary>Done by its deadline, in every round (a deadline missed before a reopen stays missed).</summary>
    private static bool MetDeadline(Case c) => c.CompletedAt <= c.DueAt && !c.MissedDeadlineBefore;

    private static bool In(DateTimeOffset? at, DateTimeOffset from, DateTimeOffset to) => at >= from && at < to;

    private static double? Average(IEnumerable<double> values)
    {
        var list = values.ToList();
        return list.Count == 0 ? null : Math.Round(list.Average(), 1);
    }

    private static double? Rate(int part, int whole) => whole == 0 ? null : Math.Round((double)part / whole, 3);

    private static DateTime? Local(DateTimeOffset? at) => at?.ToOffset(Vietnam).DateTime;
}
