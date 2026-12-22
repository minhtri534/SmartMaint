using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Cases.Dtos;

namespace SmartMaint.Api.Modules.Cases;

/// <summary>
/// Meeting 07/11, the staff's side of a case: approve with the work order form (technician, planned window, tasks),
/// one Edit instead of change urgency / continue / close / reopen, Reassign (a new technician on taken work = a new
/// case), a repeated request handed to the case it repeats, outside parties marked on the tasks, followers.
/// </summary>
internal sealed partial class CaseService
{
    private const int TaskDescriptionMax = 500;

    /// <summary>
    /// Leader 09/12: the start of the history line a reassign writes. A reassign before anyone took the work keeps the
    /// status, so the timers that read "when did the case reach this status" skip these rows.
    /// </summary>
    internal const string ReassignedPrefix = "Reassigned to ";

    private const int FollowerMatches = 20;

    public async Task<FollowerOptionsResponse> GetFollowerOptionsAsync(long id, string? search, CancellationToken cancellationToken)
    {
        var scope = await LoadScopeAsync(cancellationToken);
        var c = await Visible(db.Cases.AsNoTracking(), scope)
            .Where(x => x.Id == id)
            .Select(x => new { x.RequestingCustomerId, Followers = x.Followers.Select(f => f.CustomerId).ToList() })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw CaseErrors.NotFound();

        var customers = db.Customers.AsNoTracking().Where(x => x.Status == UserStatus.Active && x.Id != c.RequestingCustomerId);
        var current = await customers.Where(x => c.Followers.Contains(x.Id))
            .OrderBy(x => x.FullName)
            .Select(x => new FollowerOptionResponse(x.Id, x.FullName, x.Username, x.Email))
            .ToListAsync(cancellationToken);

        var words = search?.Trim().ToLower();
        var matches = await customers
            .Where(x => !c.Followers.Contains(x.Id))
            .Where(x => string.IsNullOrEmpty(words) || x.Username.ToLower().Contains(words)
                        || x.Email.ToLower().Contains(words) || x.FullName.ToLower().Contains(words))
            .OrderBy(x => x.FullName)
            .Take(FollowerMatches)
            .Select(x => new FollowerOptionResponse(x.Id, x.FullName, x.Username, x.Email))
            .ToListAsync(cancellationToken);
        return new FollowerOptionsResponse(current, matches);
    }

    public Task<CaseDetailResponse> SetFollowersAsync(long id, SetFollowersRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.ManageFollowers, async (c, now) =>
        {
            await SyncFollowersAsync(c, request.CustomerIds, now, cancellationToken);
            return null;
        }, cancellationToken);

    public Task<CaseDetailResponse> ReassignAsync(long id, ReassignRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Reassign, async (c, now) =>
        {
            c.EnsureVersion(request.Version);
            if (request.TechnicianId == c.AssignedTechnicianId)
            {
                throw CaseErrors.SameTechnician();
            }

            if (CaseTransitions.Taken.Contains(c.Status))
            {
                var input = new WorkOrderInput(c.Priority.Code, c.CategoryId, null, null, c.PlannedStartAt, c.PlannedEndAt, null);
                return await ContinueInNewCaseAsync(c, request.TechnicianId, input, now, cancellationToken);
            }

            return await ChangeTechnicianAsync(c, request.TechnicianId, cancellationToken);
        }, cancellationToken);

    public Task<CaseDetailResponse> ApproveAsync(long id, ApproveCaseRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Approve, async (c, now) =>
        {
            c.EnsureVersion(request.Version);
            c.StaffId ??= currentUser.Id;
            var notes = await ApplyWorkOrderAsync(
                c,
                new WorkOrderInput(
                    request.Urgency, request.ServiceTypeId ?? c.CategoryId, request.Title, request.Description,
                    request.PlannedStartAt, request.PlannedEndAt, request.Tasks),
                now,
                cancellationToken);
            var technician = await ActiveTechnicianAsync(request.TechnicianId, cancellationToken);
            await EnsureTechnicianFreeAsync(c, technician, cancellationToken);
            c.AssignedTechnicianId = technician.Id;
            c.Technician = technician;
            c.ForgetAlerts(CaseAlertKind.AcceptReminder);
            return string.Join(' ', [$"Assigned to {technician.FullName}.", .. notes]);
        }, cancellationToken);

    public Task<CaseDetailResponse> RejectAsync(long id, RejectCaseRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Reject, async (c, now) =>
        {
            c.StaffId ??= currentUser.Id;
            var reason = $"{RejectLabels[request.Reason]}: {request.Note.Trim()}";
            if (request.Reason != RejectReason.Duplicate || request.Duplicate is not { } duplicate)
            {
                return reason;
            }

            var target = await HandOverDuplicateAsync(c, duplicate, now, cancellationToken);
            db.Touch(target); // it may have a new task or follower: a form opened before must not drop them
            return $"{reason} (see {Case.CodeOf(target.Id)})";
        }, cancellationToken);

    public Task<CaseDetailResponse> EditAsync(long id, EditCaseRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Edit, async (c, now) =>
        {
            c.EnsureVersion(request.Version);
            if (request.StatusChange is { } change && !StatusChangesOf(c, now).Contains(change))
            {
                throw CaseErrors.StatusChangeNotAllowed();
            }

            // Audit 22/12: the work is reported done, so its urgency (and its deadline) is settled, unless it starts over.
            if (c.Status == CaseStatus.Completed && request.Urgency != c.Priority.Code && request.StatusChange != EditStatusChange.Reopen)
            {
                throw CaseErrors.UrgencyLocked();
            }

            // Until the work starts the expected due time is counted from the planned start (meeting note 18/11). A case
            // that leaves the emergency flow loses its 24/7 deadline, so it needs one too (audit 22/12).
            if (request.PlannedStartAt is null && c.StartedAt is null && request.Urgency != CasePriority.Emergency
                && (c.DueAt is null || c.EmergencyAt is not null))
            {
                throw CaseErrors.PlannedStartRequired();
            }

            var input = new WorkOrderInput(
                request.Urgency, request.ServiceTypeId, request.Title, request.Description,
                request.PlannedStartAt, request.PlannedEndAt, request.Tasks);

            // First: the round that ends here is judged by its own deadline, not by the one a new urgency gives.
            if (request.StatusChange == EditStatusChange.Reopen)
            {
                ClearForReopen(c, now, request.Reason!.Trim());
            }

            var windowBefore = (c.PlannedStartAt, c.PlannedEndAt);
            var notes = await ApplyWorkOrderAsync(c, input, now, cancellationToken);
            if (c.Technician is { } assigned && windowBefore != (c.PlannedStartAt, c.PlannedEndAt))
            {
                await EnsureTechnicianFreeAsync(c, assigned, cancellationToken);
            }

            string? reason = null;
            switch (request.StatusChange)
            {
                case EditStatusChange.Continue:
                    c.HoldReason = null;
                    if (c.Technician is { Status: not UserStatus.Active })
                    {
                        // Nobody left to go on with it: their hours are billed, then it waits for a new technician.
                        SetLabourCost(c);
                        DropInactiveTechnician(c);
                        c.Status = CaseStatus.Approved;
                        reason = "Waits for a new technician.";
                        break;
                    }

                    c.Status = CaseStatus.InProgress;
                    BeginWork(c, now);
                    reason = "The technician continues.";
                    break;
                case EditStatusChange.Close:
                    c.Status = CaseStatus.Closed;
                    c.ClosedAt = now;
                    // Only the requester may rate (a follower only reads, meeting 07/11): followers are told it was closed.
                    if (c.RequestingCustomerId is { } requester)
                    {
                        notifications.Send([requester], $"{Case.CodeOf(c.Id)} \"{c.Title}\" was closed. Please rate the repair.", c.Id);
                    }

                    notifications.Send(
                        [.. c.Followers.Select(f => f.CustomerId)], $"{Case.CodeOf(c.Id)} \"{c.Title}\" you follow was closed.", c.Id);
                    await NotifyEmergencyClosedAsync(c, await StaffOfBuildingAsync(c.Room.Floor.BuildingId, cancellationToken), cancellationToken);
                    break;
                case EditStatusChange.Reopen:
                    reason = request.Reason!.Trim();
                    c.Status = CaseStatus.Reopened;
                    notifications.Send(
                        [.. CustomersOf(c), .. (c.AssignedTechnicianId is { } t ? new[] { t } : [])],
                        $"{Case.CodeOf(c.Id)} \"{c.Title}\" was reopened: {reason}",
                        c.Id);
                    break;
            }

            if (request.StatusChange is null && notes.Count > 0 && c.AssignedTechnicianId is { } technicianId)
            {
                notifications.Send([technicianId], $"{Case.CodeOf(c.Id)} \"{c.Title}\" was updated: {string.Join(' ', notes)}", c.Id);
            }

            // F6 counts the emergencies that were not one (the only edit kept in the history besides status changes).
            return reason ?? notes.FirstOrDefault(n => n.StartsWith(CaseHistoryTags.NotAnEmergency, StringComparison.Ordinal));
        }, cancellationToken);

    public Task<CaseDetailResponse> SetTaskThirdPartyAsync(
        long id, long taskId, SetTaskThirdPartyRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.SetTaskThirdParty, (c, now) =>
        {
            var task = c.Tasks.SingleOrDefault(t => t.Id == taskId) ?? throw CaseErrors.TaskNotFound();
            if (request.ThirdParty)
            {
                // BM02 SR-23: only a task without a result, so a result the technician recorded is never overwritten.
                if (task.Status != CaseTaskStatus.Pending)
                {
                    throw CaseErrors.TaskHasResult(task.Name);
                }

                task.DoneBy = TaskDoneBy.ThirdParty;
                task.Status = CaseTaskStatus.Pass;
                task.DoneAt = now;
            }
            else if (task.DoneBy == TaskDoneBy.ThirdParty)
            {
                // Back to the technician, who can only work on it while the case is open (not once reported complete).
                if (c.Status == CaseStatus.Completed)
                {
                    throw CaseErrors.TaskGiveBackCompleted(task.Name);
                }

                task.DoneBy = null;
                task.Status = CaseTaskStatus.Pending;
                task.DoneAt = null;
            }

            return Task.FromResult<string?>(null);
        }, cancellationToken);

    public Task<CaseDetailResponse> OutsourceAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Outsource, (c, now) =>
        {
            // Meeting 07/11: agreed with the party outside the system; the staff then marks the tasks it does.
            StopClock(c, now);
            HandOver(c, now);
            c.HoldReason = HoldReason.WaitingThirdParty;
            var text = $"{Case.CodeOf(c.Id)} \"{c.Title}\" was handed to an outside party.";
            notifications.Send(c.AssignedTechnicianId is { } t ? [t] : [], text, c.Id);
            notifications.Send(CustomersOf(c), text, c.Id);
            return Task.FromResult<string?>($"{CaseHistoryTags.HandedOver}.");
        }, cancellationToken, CaseEventType.HandedOver);

    /// <summary>The status changes the Edit form may offer for this case now (computed here, drawn by the web).</summary>
    internal static List<EditStatusChange> StatusChangesOf(Case c, DateTimeOffset now) => c.Status switch
    {
        CaseStatus.OnHold => [EditStatusChange.Continue],
        CaseStatus.Completed => [EditStatusChange.Close, EditStatusChange.Reopen],
        _ => [],
    };

    // ----- helpers ----------------------------------------------------------------------------------------------

    private sealed record WorkOrderInput(
        CasePriority Urgency,
        long ServiceTypeId,
        string? Title,
        string? Description,
        DateTimeOffset? PlannedStartAt,
        DateTimeOffset? PlannedEndAt,
        IReadOnlyList<TaskLineRequest>? Tasks);

    /// <summary>
    /// The fields the approve and edit forms share. Returns what changed in words (category, urgency) for the history
    /// reason or the technician's notification.
    /// </summary>
    private async Task<List<string>> ApplyWorkOrderAsync(Case c, WorkOrderInput input, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(input.Title))
        {
            c.Title = input.Title.Trim();
        }

        if (!string.IsNullOrWhiteSpace(input.Description))
        {
            c.Description = input.Description.Trim();
        }

        if (input.ServiceTypeId != c.CategoryId)
        {
            var category = await db.CaseCategories
                .SingleOrDefaultAsync(x => x.Id == input.ServiceTypeId && x.ArchivedAt == null, cancellationToken)
                ?? throw CaseErrors.UnknownServiceType();
            if (category.AssetTypeId is { } typeId && c.AssetId is { } assetId
                && !await db.Assets.AnyAsync(a => a.Id == assetId && a.TypeId == typeId, cancellationToken))
            {
                throw CaseErrors.FaultNotForAsset();
            }

            notes.Add($"Category corrected from {CaseMapper.ServiceTypeName(c.Category)} to {CaseMapper.ServiceTypeName(category)}.");
            c.CategoryId = category.Id;
            c.Category = category;
        }

        notes.AddRange(await ApplyUrgencyAsync(c, input.Urgency, now, cancellationToken));
        // Council 21/12: a new planned start cannot be in the past (a few minutes of slack for filling in the form).
        // The form works in whole minutes: a stored time that only differs by its seconds was not changed (audit 22/12).
        var plannedStart = SameMinute(input.PlannedStartAt, c.PlannedStartAt) ? c.PlannedStartAt : input.PlannedStartAt;
        var plannedEnd = SameMinute(input.PlannedEndAt, c.PlannedEndAt) ? c.PlannedEndAt : input.PlannedEndAt;
        if (plannedStart is { } start && start != c.PlannedStartAt && start < now - PlannedStartSlack)
        {
            throw CaseErrors.PlannedStartPast();
        }

        c.PlannedStartAt = plannedStart?.ToUniversalTime();
        c.PlannedEndAt = plannedEnd?.ToUniversalTime();
        SyncTasks(c, input.Tasks, keepFinishedOf: null);
        return notes;
    }

    private static bool SameMinute(DateTimeOffset? a, DateTimeOffset? b) =>
        a is { } x && b is { } y && x.UtcTicks / TimeSpan.TicksPerMinute == y.UtcTicks / TimeSpan.TicksPerMinute;

    /// <summary>
    /// The urgency, with what it means for the clocks: Emergency enters F4 (24/7 from now); leaving Emergency goes back
    /// to F3 (counted from the start of work); another level moves the deadline from the start of work (O08), except
    /// on a preventive work order not started yet, which keeps the due day of its plan. A deadline that was already missed
    /// stays (audit 22/12): a lower urgency does not make late work on time.
    /// </summary>
    private async Task<List<string>> ApplyUrgencyAsync(Case c, CasePriority urgency, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var notes = new List<string>();
        var before = c.Priority;
        var priority = before.Code == urgency
            ? before
            : await db.PriorityLevels.SingleAsync(p => p.Code == urgency, cancellationToken);
        c.PriorityLevelId = priority.Id;
        c.Priority = priority;
        if (priority.Id != before.Id)
        {
            notes.Add($"Urgency {before.Name} → {priority.Name}.");
        }

        if (urgency == CasePriority.Emergency)
        {
            if (c.EmergencyAt is null)
            {
                // The 24/7 deadline replaces the old one; that it was missed is not forgotten.
                c.MissedDeadlineBefore |= (c.CompletedAt ?? now) > c.DueAt;
                // The staff decided it: already acknowledged, nobody to chase.
                EnterEmergency(c, priority, now, acknowledged: true);
                notes.Add("Handed over to the emergency flow.");
            }

            return notes;
        }

        var leftEmergency = c.EmergencyAt is not null;
        if (leftEmergency)
        {
            // K04: not an emergency after all.
            c.EmergencyAt = null;
            c.AcknowledgedAt ??= now;
            notes.Add($"{CaseHistoryTags.NotAnEmergency}, moved back to the normal flow.");
        }

        // A preventive work order not started yet keeps the due day of its plan: its urgency does not set it.
        var keepPlanDueDay = c.IsPreventive && c.StartedAt is null && !leftEmergency;
        if ((priority.Id != before.Id || leftEmergency) && !keepPlanDueDay)
        {
            var oldDue = c.DueAt;
            var newDue = c.StartedAt?.AddHours(priority.SlaHours);
            var missed = !leftEmergency && oldDue is { } passed && (c.CompletedAt ?? now) > passed;
            if (!(missed && newDue > oldDue))
            {
                c.DueAt = newDue;
                c.ForgetAlerts(CaseAlertKind.SlaWarning, CaseAlertKind.SlaOverdue);
            }

            // More time for the same work is a deadline move like any other: it is kept in the history.
            if (!leftEmergency && oldDue is not null && c.DueAt > oldDue)
            {
                c.History.Add(new CaseStatusHistory
                {
                    NewStatus = c.Status,
                    ChangedById = currentUser.Id,
                    ChangedAt = now,
                    EventType = CaseEventType.DeadlineMoved,
                    Reason = $"{CaseHistoryTags.DeadlineMoved} to {c.DueAt:yyyy-MM-dd HH:mm} UTC: urgency {before.Name} → {priority.Name}.",
                });
            }
        }

        return notes;
    }

    /// <summary>
    /// Makes the task list match the form: rename / add, remove the ones left out that have no result yet. No task at
    /// all = one task named after the case (every case has tasks, meeting 07/11). <paramref name="keepFinishedOf"/>:
    /// ids that stayed in the previous case and are ignored here.
    /// </summary>
    private void SyncTasks(Case c, IReadOnlyList<TaskLineRequest>? lines, IReadOnlySet<long>? keepFinishedOf)
    {
        if (lines is not null)
        {
            var wanted = lines.Where(l => l.Id is not null && keepFinishedOf?.Contains(l.Id.Value) != true).ToList();
            var keep = wanted.Select(l => l.Id!.Value).ToHashSet();
            foreach (var task in c.Tasks.Where(t => !keep.Contains(t.Id)).ToList())
            {
                if (task.Status != CaseTaskStatus.Pending || task.DoneBy is not null)
                {
                    throw CaseErrors.TaskAlreadyDone(task.Name);
                }

                c.Tasks.Remove(task);
                db.CaseTasks.Remove(task);
            }

            foreach (var line in wanted)
            {
                var task = c.Tasks.SingleOrDefault(t => t.Id == line.Id) ?? throw CaseErrors.TaskNotFound();
                task.Name = line.Name.Trim();
                task.Description = Clean(line.Description);
            }

            foreach (var line in lines.Where(l => l.Id is null))
            {
                c.Tasks.Add(new CaseTask { Name = line.Name.Trim(), Description = Clean(line.Description), Status = CaseTaskStatus.Pending });
            }
        }

        if (c.Tasks.Count == 0)
        {
            c.Tasks.Add(new CaseTask { Name = c.Title, Status = CaseTaskStatus.Pending });
        }
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>The followers become exactly <paramref name="customerIds"/>.</summary>
    private async Task SyncFollowersAsync(Case c, IReadOnlyList<long> customerIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var wanted = customerIds.Where(x => x != c.RequestingCustomerId).ToHashSet();
        var valid = await db.Customers
            .Where(x => wanted.Contains(x.Id) && x.Status == UserStatus.Active)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        if (valid.Count != wanted.Count)
        {
            throw CaseErrors.InvalidFollower();
        }

        foreach (var follower in c.Followers.Where(f => !wanted.Contains(f.CustomerId)).ToList())
        {
            c.Followers.Remove(follower);
            db.CaseFollowers.Remove(follower);
        }

        foreach (var customerId in wanted.Where(x => c.Followers.All(f => f.CustomerId != x)))
        {
            c.Followers.Add(new CaseFollower { CustomerId = customerId, AddedAt = now });
            notifications.Send([customerId], $"You now follow {Case.CodeOf(c.Id)} \"{c.Title}\".", c.Id);
        }
    }

    /// <summary>A case nobody has taken yet simply gets the new technician.</summary>
    /// <summary>Leader 09/12: returns the history line ("Reassigned to … (was …)"), so the timeline shows the change.</summary>
    private async Task<string> ChangeTechnicianAsync(Case c, long technicianId, CancellationToken cancellationToken)
    {
        var before = c.AssignedTechnicianId;
        var beforeName = c.Technician?.FullName;
        var hoursBefore = c.ActualCompletionHours;
        var code = Case.CodeOf(c.Id);
        var technician = await ActiveTechnicianAsync(technicianId, cancellationToken);
        await EnsureTechnicianFreeAsync(c, technician, cancellationToken);
        c.AssignedTechnicianId = technician.Id;
        c.Technician = technician;
        KeepEarlierLabour(c);
        c.ForgetAlerts(CaseAlertKind.AcceptReminder);
        notifications.Send([technician.Id], $"{code} \"{c.Title}\" was assigned to you.", c.Id);

        if (before is { } old)
        {
            notifications.Send([old], $"{code} \"{c.Title}\" was given to another technician.", c.Id);
        }

        var line = $"{ReassignedPrefix}{technician.FullName}";
        var earlier = hoursBefore is { } hours ? $" {hours:0.##} h of work were recorded before." : string.Empty;
        return (beforeName is null ? $"{line}." : $"{line} (was {beforeName}).") + earlier;
    }

    /// <summary>How far in the past a new planned start may be: the time it takes to fill in the form.</summary>
    internal static readonly TimeSpan PlannedStartSlack = TimeSpan.FromMinutes(15);

    /// <summary>The planned length of a job without a planned end, for the double-booking check.</summary>
    internal static readonly TimeSpan DefaultJobLength = TimeSpan.FromHours(1);

    /// <summary>
    /// Council 21/12: a technician is not booked on two jobs at the same time. Only planned jobs count (an emergency has
    /// no planned window); the other job is one the technician still has to do.
    /// </summary>
    private async Task EnsureTechnicianFreeAsync(Case c, Technician technician, CancellationToken cancellationToken)
    {
        if (c.PlannedStartAt is not { } start)
        {
            return;
        }

        var end = c.PlannedEndAt ?? start + DefaultJobLength;
        if (end <= clock.GetUtcNow())
        {
            return; // the planned time is over: nothing left to clash with
        }

        await db.LockTechnicianAsync(technician.Id, cancellationToken);
        var clash = await db.Cases.AsNoTracking()
            .Where(x => x.Id != c.Id && x.AssignedTechnicianId == technician.Id && CaseTransitions.Handling.Contains(x.Status)
                        && x.PlannedStartAt != null && x.PlannedStartAt < end
                        && (x.PlannedEndAt ?? x.PlannedStartAt.Value.AddHours(1)) > start)
            .OrderBy(x => x.PlannedStartAt)
            .Select(x => new { x.Id, x.PlannedStartAt, x.PlannedEndAt })
            .FirstOrDefaultAsync(cancellationToken);
        if (clash is not null)
        {
            throw CaseErrors.TechnicianBusy(technician.FullName, Case.CodeOf(clash.Id));
        }
    }

    private async Task<Technician> ActiveTechnicianAsync(long id, CancellationToken cancellationToken) =>
        await db.Technicians.SingleOrDefaultAsync(t => t.Id == id && t.Status == UserStatus.Active, cancellationToken)
        ?? throw CaseErrors.InvalidTechnician();

    /// <summary>
    /// Meeting 07/11, Leader 09/11: the old technician already took the work, so a new case continues it. The tasks they
    /// finished stay here and this case closes (their hours and labour count); the unfinished tasks move to the new case,
    /// which links back (PreviousCaseId) and waits for the new technician to accept. The SLA clock keeps running.
    /// </summary>
    private async Task<string> ContinueInNewCaseAsync(
        Case c,
        long technicianId,
        WorkOrderInput input,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var technician = await ActiveTechnicianAsync(technicianId, cancellationToken);
        await db.Entry(c).Collection(x => x.Images).LoadAsync(cancellationToken);

        var next = new Case
        {
            RequestingCustomerId = c.RequestingCustomerId,
            RoomId = c.RoomId,
            Room = c.Room,
            AssetId = c.AssetId,
            CategoryId = c.CategoryId,
            Category = c.Category,
            TriggerWorkOrderId = c.TriggerWorkOrderId,
            PlanDueDate = c.PlanDueDate,
            Title = c.Title,
            Description = c.Description,
            Status = CaseStatus.Approved,
            PriorityLevelId = c.PriorityLevelId,
            Priority = c.Priority,
            StaffId = c.StaffId ?? currentUser.Id,
            AssignedTechnicianId = technician.Id,
            Technician = technician,
            SubmittedAt = c.SubmittedAt,
            StartedAt = c.StartedAt,
            DueAt = c.DueAt,
            EmergencyAt = c.EmergencyAt,
            AcknowledgedAt = c.AcknowledgedAt,
            MissedDeadlineBefore = c.MissedDeadlineBefore,
            PlannedStartAt = c.PlannedStartAt,
            PlannedEndAt = c.PlannedEndAt,
            PreviousCaseId = c.Id,
        };
        foreach (var image in c.Images.Where(i => i.Kind == CaseImageKind.Report))
        {
            next.Images.Add(new CaseImage { Kind = image.Kind, Image = image.Image });
        }

        foreach (var follower in c.Followers)
        {
            next.Followers.Add(new CaseFollower { CustomerId = follower.CustomerId, AddedAt = now });
        }

        // Meeting note 18/11: the old case keeps its whole task list; the unfinished tasks are marked Moved there and go
        // on as copies (with their notes and photos) in the new case.
        await db.Entry(c).Collection(x => x.Tasks).Query().Include(t => t.Notes).Include(t => t.Images).LoadAsync(cancellationToken);
        var finished = c.Tasks.Where(t => t.Status != CaseTaskStatus.Pending || t.DoneBy is not null).ToList();
        foreach (var task in c.Tasks.Except(finished).ToList())
        {
            task.Status = CaseTaskStatus.Moved;
            next.Tasks.Add(new CaseTask
            {
                Name = task.Name,
                Description = task.Description,
                Status = CaseTaskStatus.Pending,
                Notes = task.Notes.Select(n => new TaskNote { Note = n.Note }).ToList(),
                Images = task.Images.Select(i => new TaskImage { Image = i.Image, Notes = i.Notes }).ToList(),
            });
        }

        await ApplyWorkOrderAsync(next, input with { Tasks = null }, now, cancellationToken);
        await EnsureTechnicianFreeAsync(next, technician, cancellationToken);
        SyncTasks(next, input.Tasks, keepFinishedOf: null);
        next.History.Add(new CaseStatusHistory
        {
            NewStatus = CaseStatus.Approved,
            ChangedById = currentUser.Id,
            ChangedAt = now,
            Reason = $"Continues {Case.CodeOf(c.Id)}, assigned to {technician.FullName}.",
        });
        db.Cases.Add(next);
        await db.SaveChangesAsync(cancellationToken);

        // The old case: what its technician did, closed.
        var oldTechnician = c.AssignedTechnicianId;
        c.CompletedAt ??= now;
        c.ClosedAt = now;
        c.HoldReason = null;
        if (c.StartedAt is not null)
        {
            StopClock(c, now);
            SetLabourCost(c);
        }

        c.Status = CaseStatus.Closed;

        var nextCode = Case.CodeOf(next.Id);
        notifications.Send([technician.Id], $"{nextCode} \"{next.Title}\" was assigned to you (continues {Case.CodeOf(c.Id)}).", next.Id);
        notifications.Send(oldTechnician is { } old ? [old] : [], $"{Case.CodeOf(c.Id)} \"{c.Title}\" was given to {technician.FullName} as {nextCode}.", c.Id);
        notifications.Send(CustomersOf(next), $"{Case.CodeOf(c.Id)} \"{c.Title}\" continues as {nextCode} with another technician.", c.Id);
        return $"Reassigned to {technician.FullName}: continued in {nextCode}.";
    }

    /// <summary>
    /// A repeated request (meeting 07/11, replaces merge): its content may become a task of the case it repeats, its photos
    /// may be copied there, and its customer may follow that case. The caller then rejects this request as a duplicate.
    /// </summary>
    private async Task<Case> HandOverDuplicateAsync(Case c, DuplicateOfRequest duplicate, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var target = await WithRefs().SingleOrDefaultAsync(x => x.Id == duplicate.CaseId, cancellationToken);
        if (target is null || target.Id == c.Id || target.IsPreventive
            || target.Room.Floor.BuildingId != c.Room.Floor.BuildingId
            || target.Status is CaseStatus.Rejected or CaseStatus.Cancelled or CaseStatus.Closed)
        {
            throw CaseErrors.InvalidDuplicateTarget();
        }

        var code = Case.CodeOf(c.Id);
        var targetCode = Case.CodeOf(target.Id);

        // Meeting note 18/11: the repeat can still be opened, but it counts as one problem with the case it repeats.
        c.MergedIntoCaseId = target.Id;
        if (duplicate.AddAsTask)
        {
            // Audit 22/12: the technician can no longer work on a task of a case they reported complete.
            if (target.Status == CaseStatus.Completed)
            {
                throw CaseErrors.DuplicateTargetCompleted(targetCode);
            }

            var description = $"From {code}: {c.Description}";
            target.Tasks.Add(new CaseTask
            {
                Name = c.Title,
                Description = description.Length > TaskDescriptionMax ? description[..TaskDescriptionMax] : description,
                Status = CaseTaskStatus.Pending,
            });
            notifications.Send(target.AssignedTechnicianId is { } t ? [t] : [], $"{targetCode} \"{target.Title}\" has a new task: {c.Title}.", target.Id);
        }

        if (duplicate.CopyPhotos)
        {
            await db.Entry(c).Collection(x => x.Images).LoadAsync(cancellationToken);
            foreach (var image in c.Images.Where(i => i.Kind == CaseImageKind.Report))
            {
                target.Images.Add(new CaseImage { Kind = CaseImageKind.Report, Image = image.Image });
            }
        }

        if (duplicate.AddFollower && c.RequestingCustomerId is { } customerId
            && customerId != target.RequestingCustomerId && target.Followers.All(f => f.CustomerId != customerId))
        {
            target.Followers.Add(new CaseFollower { CustomerId = customerId, AddedAt = now });
        }

        return target;
    }
}
