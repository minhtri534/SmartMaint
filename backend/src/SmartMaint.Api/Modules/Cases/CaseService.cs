using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Common.Storage;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Notifications;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit;

namespace SmartMaint.Api.Modules.Cases;

internal sealed partial class CaseService(
    AppDbContext db,
    ICurrentUser currentUser,
    IFileStorage storage,
    INotificationService notifications,
    IAuditService audit,
    TimeProvider clock) : ICaseService
{
    /// <summary>The customer may report "not fixed" / the staff member may reopen a closed case for this long (F3 step 12).</summary>
    private static readonly TimeSpan ReopenWindow = TimeSpan.FromDays(7);

    private const string PhotoFolder = "cases";
    private const string ReceiptFolder = "receipts";
    private const string LabourLine = "Labour";

    /// <summary>The labour line of a technician who worked on the case before the current one: it is final.</summary>
    internal const string EarlierLabourLine = "Labour (earlier technician)";

    private static readonly Dictionary<RejectReason, string> RejectLabels = new()
    {
        [RejectReason.MissingInfo] = "Missing information",
        [RejectReason.OutOfScope] = "Outside the building's service scope",
        [RejectReason.Duplicate] = "A case for this problem already exists",
    };

    private static readonly Dictionary<ExtendDueReason, string> ExtendLabels = new()
    {
        [ExtendDueReason.WaitingParts] = "waiting for parts",
        [ExtendDueReason.CustomerRescheduled] = "the customer asked for another time",
        [ExtendDueReason.LargerThanExpected] = "the work is larger than expected",
        [ExtendDueReason.Other] = "other reason",
    };

    // ----- reads ------------------------------------------------------------------------------------------------

    public async Task<PagedResult<CaseSummaryResponse>> ListAsync(PageRequest page, CancellationToken cancellationToken)
    {
        var scope = await LoadScopeAsync(cancellationToken);
        var query = Visible(WithRefs().AsNoTracking().AsSplitQuery(), scope);

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(c => c.SubmittedAt).ThenByDescending(c => c.Id)
            .Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<CaseSummaryResponse>(rows.Select(CaseMapper.ToSummary).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<CaseDetailResponse> GetAsync(long id, CancellationToken cancellationToken)
    {
        var scope = await LoadScopeAsync(cancellationToken);
        return await DetailAsync(Visible(WithDetail().AsNoTracking(), scope), id, scope, cancellationToken);
    }

    private async Task<CaseDetailResponse> DetailAsync(IQueryable<Case> cases, long id, Scope scope, CancellationToken cancellationToken)
    {
        var c = await cases.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw CaseErrors.NotFound();

        var photoUrls = await storage.GetUrlsAsync(
            [
                .. c.Images.Select(i => i.Image),
                .. c.Tasks.SelectMany(t => t.Images).Select(i => i.Image),
                .. c.Costs.Where(x => x.ReceiptImage != null).Select(x => x.ReceiptImage!),
            ],
            cancellationToken);
        var mergedCaseIds = await db.Cases.Where(x => x.MergedIntoCaseId == c.Id).OrderBy(x => x.Id).Select(x => x.Id)
            .ToListAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var allowed = AllowedActions(c, scope, now);
        var extras = new CaseMapper.DetailExtras(
            mergedCaseIds,
            scope.Role is UserRole.Staff or UserRole.Manager ? await DecisionInfoAsync(c, cancellationToken) : null,
            allowed.Contains(CaseAction.Edit) ? StatusChangesOf(c, now) : [],
            ForTechnician: scope.Role == UserRole.Technician);
        // Meeting 07/11: how the work is done (tasks, costs) is for the building's people only.
        return CaseMapper.ToDetail(c, allowed, photoUrls, showWork: scope.Role != UserRole.Customer, extras);
    }

    // ----- create -----------------------------------------------------------------------------------------------

    public async Task<CaseDetailResponse> CreateAsync(CreateCaseRequest request, CancellationToken cancellationToken)
    {
        var category = await db.CaseCategories
            .SingleOrDefaultAsync(x => x.Id == request.ServiceTypeId && x.ArchivedAt == null, cancellationToken)
            ?? throw CaseErrors.UnknownServiceType();

        var room = await db.Rooms.Include(r => r.Floor)
            .SingleOrDefaultAsync(r => r.Id == request.RoomId && r.DeletedAt == null, cancellationToken)
            ?? throw CaseErrors.UnknownRoom();

        // Team note 23/12: nobody would read the request while the building has no primary staff member.
        if (!await db.StaffBuildingAssignments.AnyAsync(
                a => a.BuildingId == room.Floor.BuildingId && a.IsPrimary && a.Staff.Status == UserStatus.Active, cancellationToken))
        {
            throw CaseErrors.BuildingWithoutPrimary(await db.Buildings.Where(b => b.Id == room.Floor.BuildingId)
                .Select(b => b.Name).SingleAsync(cancellationToken));
        }

        // Meeting note 18/11: any room of any building, but always about one asset in service there (Outscope 23).
        var asset = await db.Assets.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == request.AssetId && a.RoomId == room.Id && a.RetiredAt == null, cancellationToken)
            ?? throw CaseErrors.AssetNotInRoom();
        if (category.AssetTypeId is { } typeId && typeId != asset.TypeId)
        {
            throw CaseErrors.FaultNotForAsset();
        }

        // Council 21/12: a lot (bulk asset) records how many of it are broken; an item is always one.
        if (request.AffectedQuantity is { } affected && (affected < 1 || affected > asset.Quantity))
        {
            throw CaseErrors.AffectedQuantityOutOfRange(asset.Quantity);
        }

        // The customer's choice. Even an emergency waits in Pending until the staff approve it (meeting note 18/11).
        var urgency = request.Urgency ?? CasePriority.Normal;
        var priority = await db.PriorityLevels.SingleAsync(p => p.Code == urgency, cancellationToken);

        var now = clock.GetUtcNow();
        var c = new Case
        {
            RequestingCustomerId = currentUser.Id,
            RoomId = room.Id,
            AssetId = asset.Id,
            AffectedQuantity = asset.Quantity > 1 ? request.AffectedQuantity : null,
            CategoryId = category.Id,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Status = CaseStatus.Pending,
            PriorityLevelId = priority.Id,
            SubmittedAt = now,
        };

        await AddPhotosAsync(c, CaseImageKind.Report, request.Photos ?? [], cancellationToken);
        c.History.Add(new CaseStatusHistory { NewStatus = c.Status, ChangedById = currentUser.Id, ChangedAt = now });

        // The request and the staff's notification are saved together or not at all (audit 22/12).
        await using var transaction = await db.BeginTransactionIfRelationalAsync(cancellationToken);
        db.Cases.Add(c);
        await db.SaveChangesAsync(cancellationToken);

        // 01/12: every role's actions are audited; the code exists only after the first save. No title: the
        // Administrator reads the audit log but never what a case says (BR-11).
        audit.Record(AuditTarget.Case, c.Id, AuditOperation.Create, null,
            new { Code = Case.CodeOf(c.Id), Status = c.Status.ToString(), Urgency = urgency.ToString() });

        // 5.4.2: every staff member of the building (N11).
        var where = $"{room.Floor.DisplayName}, {room.RoomNumber}";
        var kind = urgency == CasePriority.Emergency ? "EMERGENCY request" : "New request";
        notifications.Send(
            await StaffOfBuildingAsync(room.Floor.BuildingId, cancellationToken),
            $"{kind} {Case.CodeOf(c.Id)} \"{c.Title}\" in {where}.",
            c.Id);

        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return await GetAsync(c.Id, cancellationToken);
    }

    // ----- status changes (one method per arrow of the state machine) ---------------------------------------------
    // Approve, Reject, Edit and the task / follower steps of the staff are in CaseService.WorkOrder.cs.

    public Task<CaseDetailResponse> CancelAsync(long id, ReasonRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Cancel, (c, now) =>
        {
            StopClock(c, now);
            return Task.FromResult<string?>(request.Reason.Trim());
        }, cancellationToken);

    public Task<CaseDetailResponse> AcceptAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Accept, (_, _) => Task.FromResult<string?>(null), cancellationToken);

    public Task<CaseDetailResponse> DeclineAsync(long id, ReasonRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Decline, (c, now) =>
        {
            // ERD: TechnicianRejections. The manager counts these declines (N10).
            c.Rejections.Add(new TechnicianRejection
            {
                TechnicianId = currentUser.Id,
                RejectedAt = now,
                Reason = request.Reason.Trim(),
            });
            // Back to the staff member (status Approved, nobody named) who chooses someone else with Edit.
            c.AssignedTechnicianId = null;
            c.Technician = null;
            return Task.FromResult<string?>(request.Reason.Trim());
        }, cancellationToken);

    // Meeting 07/11: the technician moves the status with one dropdown (In progress / On hold / Completed). In progress
    // runs the work clock; On hold and Completed stop it. Nothing else is asked (no hold reason, no repair record).

    public Task<CaseDetailResponse> StartAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Start, (c, now) =>
        {
            BeginWork(c, now);
            return Task.FromResult<string?>(null);
        }, cancellationToken);

    public Task<CaseDetailResponse> HoldAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Hold, (c, now) =>
        {
            StopClock(c, now);
            c.HoldReason = null;
            return Task.FromResult<string?>(null);
        }, cancellationToken);

    public Task<CaseDetailResponse> ResumeAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Resume, (c, now) =>
        {
            c.HoldReason = null;
            BeginWork(c, now);
            return Task.FromResult<string?>(null);
        }, cancellationToken);

    public Task<CaseDetailResponse> CompleteAsync(long id, CompleteWorkRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Complete, (c, now) =>
        {
            StopClock(c, now);
            c.CompletedAt = now;
            SetLabourCost(c);
            return Task.FromResult<string?>(null);
        }, cancellationToken);

    // ----- work hours and the technician's costs (meeting 07/11) -----------------------------------------------

    public Task<CaseDetailResponse> LogHoursAsync(long id, LogHoursRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.LogHours, (c, now) =>
        {
            c.ActualCompletionHours = Math.Round(request.Hours, 2);
            // A running clock goes on from the typed total.
            if (c.ClockStartedAt is not null)
            {
                c.ClockStartedAt = now;
            }

            return Task.FromResult<string?>(null);
        }, cancellationToken);

    public Task<CaseDetailResponse> AddCostAsync(long id, AddCostRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.AddCost, async (c, _) =>
        {
            var receipt = string.IsNullOrWhiteSpace(request.ReceiptPhoto)
                ? null
                : await storage.SaveAsync(ReceiptFolder, DataUrl.ParseImage(request.ReceiptPhoto), cancellationToken);
            c.Costs.Add(new Cost
            {
                Name = request.Name.Trim(),
                Description = Clean(request.Description),
                Amount = request.Amount,
                ReceiptCode = Clean(request.ReceiptCode),
                ReceiptImage = receipt,
                AddedById = currentUser.Id,
            });
            notifications.Send(
                StaffInCharge(c, await StaffOfBuildingAsync(c.Room.Floor.BuildingId, cancellationToken)),
                $"{c.Technician?.FullName} added a cost to {Case.CodeOf(c.Id)}: {request.Name.Trim()}, {request.Amount:N0} VND.",
                c.Id);
            return null;
        }, cancellationToken);

    public Task<CaseDetailResponse> EditCostAsync(long id, long costId, EditCostRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.EditOwnCost, async (c, _) =>
        {
            var cost = c.Costs.SingleOrDefault(x => x.Id == costId) ?? throw CaseErrors.CostNotFound();
            if (cost.AddedById != currentUser.Id)
            {
                throw CaseErrors.CostNotYours();
            }

            var code = Clean(request.ReceiptCode);
            if (code is null && cost.ReceiptImage is null && string.IsNullOrWhiteSpace(request.ReceiptPhoto))
            {
                throw CaseErrors.ReceiptRequired();
            }

            if (!string.IsNullOrWhiteSpace(request.ReceiptPhoto))
            {
                cost.ReceiptImage = await storage.SaveAsync(ReceiptFolder, DataUrl.ParseImage(request.ReceiptPhoto), cancellationToken);
            }

            cost.Name = request.Name.Trim();
            cost.Description = Clean(request.Description);
            cost.Amount = request.Amount;
            cost.ReceiptCode = code;
            return null;
        }, cancellationToken);

    /// <summary>
    /// In progress: the start time and the deadline when the work has none yet, and the clock runs. A case that continues
    /// another one keeps that one's. Every way into In progress uses it: a case handed to an outside party before its
    /// start would otherwise have no deadline (audit 22/12).
    /// </summary>
    private static void BeginWork(Case c, DateTimeOffset now)
    {
        c.StartedAt ??= now;
        c.DueAt ??= c.StartedAt.Value.AddHours(c.Priority.SlaHours);
        StartClock(c, now);
    }

    /// <summary>The work clock runs from now (In progress).</summary>
    private static void StartClock(Case c, DateTimeOffset now) => c.ClockStartedAt ??= now;

    /// <summary>Adds the running stretch to the work hours and stops the clock.</summary>
    private static void StopClock(Case c, DateTimeOffset now)
    {
        if (c.ClockStartedAt is not { } started)
        {
            return;
        }

        var stretch = (decimal)(now - started).TotalHours;
        c.ActualCompletionHours = Math.Max(0.01m, Math.Round((c.ActualCompletionHours ?? 0) + stretch, 2));
        c.ClockStartedAt = null;
    }

    /// <summary>
    /// Audit 22/12: another technician takes over a reopened case. The hours already worked stay billed at the rate of
    /// the one who worked them; the new technician counts from zero.
    /// </summary>
    private static void KeepEarlierLabour(Case c)
    {
        foreach (var line in c.Costs.Where(x => x.Kind == CostKind.Labour))
        {
            line.Name = EarlierLabourLine;
        }

        c.ActualCompletionHours = null;
    }

    /// <summary>One labour line = work hours × the technician's hourly rate (E9); replaced when the case is completed again.</summary>
    private void SetLabourCost(Case c)
    {
        var old = c.Costs.Where(x => x.Kind == CostKind.Labour && x.Name != EarlierLabourLine).ToList();
        foreach (var line in old)
        {
            c.Costs.Remove(line);
            db.Costs.Remove(line);
        }

        if (c.Technician?.HourlyRate is { } rate && rate > 0 && c.ActualCompletionHours is { } hours)
        {
            c.Costs.Add(new Cost
            {
                Kind = CostKind.Labour,
                Name = LabourLine,
                Description = $"{c.Technician.FullName}: {hours:0.##} h", // not the rate: only the Administrator sees it
                Amount = Math.Round(hours * rate, 0),
            });
        }
    }

    // ----- tasks ------------------------------------------------------------------------------------------------

    public Task<CaseDetailResponse> UpdateTaskAsync(
        long id, long taskId, UpdateTaskRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.UpdateTask, async (c, now) =>
        {
            var task = await db.CaseTasks.Include(t => t.Images).SingleOrDefaultAsync(t => t.Id == taskId && t.CaseId == c.Id, cancellationToken)
                ?? throw CaseErrors.TaskNotFound();
            if (task.DoneBy == TaskDoneBy.ThirdParty)
            {
                // Meeting 07/11: the staff marked it as done by an outside party.
                throw CaseErrors.TaskByThirdParty(task.Name);
            }

            if (request.Status == CaseTaskStatus.Fail && request.FailAction == FailAction.CreateCase && !c.IsPreventive)
            {
                // BR-07: only a checklist item of a preventive work order turns into a repair case (as both clients).
                throw CaseErrors.RepairCaseNotPreventive();
            }

            var photos = request.Photos ?? [];
            // Leader 09/12: the Update Task form edits the result (old note and photos shown); without the list it adds to it.
            var keep = request.KeepPhotoIds?.ToHashSet();
            var dropped = keep is null ? [] : task.Images.Where(i => !keep.Contains(i.Id)).ToList();
            if (request.Status == CaseTaskStatus.Fail && photos.Count == 0 && task.Images.Count == dropped.Count)
            {
                // TEC-05: a failed item needs a photo.
                throw CaseErrors.PhotoRequired(task.Name);
            }

            task.Status = request.Status;
            task.DoneBy = request.Status == CaseTaskStatus.Pending ? null : TaskDoneBy.Technician;
            task.DoneAt = request.Status == CaseTaskStatus.Pending ? null : now;
            if (keep is not null)
            {
                // The old files stay in storage; only the rows go. The audit log keeps the step.
                db.TaskImages.RemoveRange(dropped);
                db.TaskNotes.RemoveRange(await db.TaskNotes.Where(n => n.TaskId == task.Id).ToListAsync(cancellationToken));
            }

            if (!string.IsNullOrWhiteSpace(request.Note))
            {
                task.Notes.Add(new TaskNote { Note = request.Note.Trim() });
            }

            // Meeting 07/11: each photo may carry a caption (ERD: TaskImages.Notes).
            foreach (var photo in photos)
            {
                var path = await storage.SaveAsync("tasks", DataUrl.ParseImage(photo.Image), cancellationToken);
                task.Images.Add(new TaskImage { Image = path, Notes = Clean(photo.Caption) });
            }

            if (request.Status != CaseTaskStatus.Fail || request.FailAction != FailAction.CreateCase || task.RepairCaseId is not null)
            {
                return null;
            }

            // BR-07: a repair case from the failed item — F3 at Approved for the staff to name a technician (Edit),
            // F4 when dangerous.
            var urgency = request.Dangerous ? CasePriority.Emergency : CasePriority.Normal;
            var priority = await db.PriorityLevels.SingleAsync(p => p.Code == urgency, cancellationToken);
            var repair = new Case
            {
                RoomId = c.RoomId,
                AssetId = c.AssetId,
                CategoryId = c.CategoryId,
                Title = Case.FitTitle($"Repair: {task.Name}"),
                Description = $"{request.Note?.Trim()}\nFound during work order {Case.CodeOf(c.Id)}.",
                Status = CaseStatus.Approved,
                PriorityLevelId = priority.Id,
                StaffId = c.StaffId,
                SubmittedAt = now,
            };
            repair.Tasks.Add(new CaseTask { Name = repair.Title, Status = CaseTaskStatus.Pending });
            if (request.Dangerous)
            {
                // The staff still has to acknowledge it: the watch job escalates if nobody does.
                EnterEmergency(repair, priority, now, acknowledged: false);
            }
            repair.History.Add(new CaseStatusHistory
            {
                NewStatus = CaseStatus.Approved,
                ChangedById = currentUser.Id,
                ChangedAt = now,
                Reason = $"Failed task \"{task.Name}\" of {Case.CodeOf(c.Id)}.",
            });
            db.Cases.Add(repair);
            task.RepairCase = repair;
            await db.SaveChangesAsync(cancellationToken); // the message below needs the code

            var kind = request.Dangerous ? "Emergency repair" : "Repair";
            notifications.Send(
                await StaffOfBuildingAsync(c.Room.Floor.BuildingId, cancellationToken),
                $"{kind} case {Case.CodeOf(repair.Id)} \"{repair.Title}\" was made from {Case.CodeOf(c.Id)}. Choose a technician.",
                repair.Id);
            return null;
        }, cancellationToken);

    /// <summary>
    /// BR-04: by default the same technician (still on the case) gets it back and must accept again.
    /// The SLA starts over with the next "start"; the old times stay in the status history.
    /// An emergency keeps counting 24/7: its clock restarts now (F4 page 4, back to step ⑦).
    /// Audit 22/12: a deadline missed before the reopen stays missed in the statistics (F3 note O15), and a preventive work
    /// order keeps the due day of its plan.
    /// </summary>
    private void ClearForReopen(Case c, DateTimeOffset now, string? answerNote = null)
    {
        c.MissedDeadlineBefore |= c.CompletedAt > c.DueAt;
        c.StartedAt = null;
        // A preventive work order keeps the due day of its plan while that day is still ahead. A day that is over cannot be
        // met any more: whether it was missed is remembered above, and the new round gets its own deadline.
        if (!c.IsPreventive || c.DueAt <= now)
        {
            c.DueAt = null;
        }

        c.CompletedAt = null;
        c.ClosedAt = null;
        AnswerNotFixed(c, NotFixedAnswer.Reopened, answerNote, now);
        DropInactiveTechnician(c);
        c.ForgetAlerts(CaseAlertKind.SlaWarning, CaseAlertKind.SlaOverdue, CaseAlertKind.AcceptReminder);
        if (c.EmergencyAt is not null)
        {
            EnterEmergency(c, c.Priority, now, acknowledged: true);
        }
    }

    /// <summary>
    /// Audit 22/12: work never goes on with a technician whose account was deactivated. The case then has nobody, and
    /// NotifyAsync asks the staff to choose someone. True when that happened.
    /// </summary>
    private static bool DropInactiveTechnician(Case c)
    {
        if (c.Technician is null or { Status: UserStatus.Active })
        {
            return false;
        }

        c.AssignedTechnicianId = null;
        c.Technician = null;
        return true;
    }

    /// <summary>Closes the customer's open "not fixed" report, if there is one.</summary>
    private void AnswerNotFixed(Case c, NotFixedAnswer answer, string? note, DateTimeOffset now)
    {
        if (c.OpenNotFixedReport is { } report)
        {
            report.Answer = answer;
            report.AnswerNote = note;
            report.AnsweredById = currentUser.Id;
            report.AnsweredAt = now;
        }
    }

    // ----- the deadline, "not fixed", costs ---------------------------------------------------------------------

    public Task<CaseDetailResponse> ExtendDueAsync(long id, ExtendDueRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.ExtendDue, (c, _) =>
        {
            if (request.NewDueAt <= c.DueAt)
            {
                throw CaseErrors.DueNotLater();
            }

            c.DueAt = request.NewDueAt.ToUniversalTime();
            c.ForgetAlerts(CaseAlertKind.SlaWarning, CaseAlertKind.SlaOverdue);
            var note = string.IsNullOrWhiteSpace(request.Note) ? string.Empty : $" {request.Note.Trim()}";
            return Task.FromResult<string?>(
                $"{CaseHistoryTags.DeadlineMoved} to {request.NewDueAt:yyyy-MM-dd HH:mm} UTC: {ExtendLabels[request.Reason]}.{note}");
        }, cancellationToken, CaseEventType.DeadlineMoved);

    public Task<CaseDetailResponse> ReportNotFixedAsync(long id, ReasonRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.ReportNotFixed, (c, now) =>
        {
            var report = new CaseNotFixedReport { Reason = request.Reason.Trim(), ReportedAt = now };
            c.NotFixedReports.Add(report);
            return Task.FromResult<string?>($"Customer reports it is not fixed: {report.Reason}");
        }, cancellationToken);

    public Task<CaseDetailResponse> AcceptNotFixedAsync(long id, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.AcceptNotFixed, (c, now) =>
        {
            var reason = $"Not-fixed report accepted: {c.OpenNotFixedReport?.Reason}";
            ClearForReopen(c, now);
            return Task.FromResult<string?>(reason);
        }, cancellationToken);

    public Task<CaseDetailResponse> ReopenAsync(long id, ReasonRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Reopen, (c, now) =>
        {
            var reason = request.Reason.Trim();
            ClearForReopen(c, now, reason);
            notifications.Send(
                [.. CustomersOf(c), .. (c.AssignedTechnicianId is { } t ? new[] { t } : [])],
                $"{Case.CodeOf(c.Id)} \"{c.Title}\" was reopened: {reason}",
                c.Id);
            return Task.FromResult<string?>(reason);
        }, cancellationToken);

    public Task<CaseDetailResponse> DeclineNotFixedAsync(long id, ReasonRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.DeclineNotFixed, (c, now) =>
        {
            var note = request.Reason.Trim();
            AnswerNotFixed(c, NotFixedAnswer.Declined, note, now);
            return Task.FromResult<string?>($"Not-fixed report declined: {note}");
        }, cancellationToken);

    public Task<CaseDetailResponse> UpdateCostsAsync(long id, UpdateCostsRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.UpdateCosts, (c, _) =>
        {
            // The list becomes the form's lines: kept lines (by id) keep their receipt, the others are new. A line left out
            // is removed, so the form must have seen the lines as they are now (audit 22/12).
            c.EnsureVersion(request.Version);
            var keep = request.Lines.Where(l => l.Id is not null).Select(l => l.Id!.Value).ToHashSet();
            var removed = c.Costs.Where(x => !keep.Contains(x.Id)).ToList();
            foreach (var line in removed)
            {
                c.Costs.Remove(line);
                db.Costs.Remove(line);
            }

            foreach (var line in request.Lines)
            {
                var cost = line.Id is { } costId
                    ? c.Costs.SingleOrDefault(x => x.Id == costId) ?? throw CaseErrors.CostNotFound()
                    : new Cost { AddedById = currentUser.Id };
                cost.Name = line.Name.Trim();
                cost.Description = Clean(line.Description);
                cost.Amount = line.Amount;
                if (line.Id is null)
                {
                    c.Costs.Add(cost);
                }
            }

            // How many, not which: the Administrator reads the audit log, not what is written on a case (BR-11).
            if (removed.Count > 0)
            {
                audit.Record(AuditTarget.Case, c.Id, AuditOperation.Action, null,
                    new { Code = Case.CodeOf(c.Id), Action = "RemoveCostLines", Lines = removed.Count });
            }

            return Task.FromResult<string?>(null);
        }, cancellationToken);

    public Task<CaseDetailResponse> RateAsync(long id, RateCaseRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.Rate, (c, now) =>
        {
            // One rating per case: after a reopen the customer rates the new repair, which replaces the old stars.
            c.Rating ??= new CaseRating();
            c.Rating.Stars = request.Stars;
            c.Rating.Comment = Clean(request.Comment);
            c.Rating.RatedAt = now;
            return Task.FromResult<string?>(null);
        }, cancellationToken);

    // ----- the one place a status changes -----------------------------------------------------------------------

    /// <summary>
    /// Loads the case inside the caller's scope, checks the action against the state machine, runs <paramref name="apply"/>
    /// (which changes the fields and returns the reason for the history, if any), moves the status and writes one history
    /// row when the status changed. Meeting 07/11: only status changes are kept; the exceptions are the F4 emergency log
    /// (its lines are its content) and the deadline moves and "not an emergency" rows F6 counts.
    /// <paramref name="eventType"/>: what the history row records, when it is more than the status change.
    /// Audit 22/12: everything happens in one transaction, and every action raises the version of the case, so of two
    /// people acting at the same moment the second one gets a 409.
    /// </summary>
    private async Task<CaseDetailResponse> ActAsync(
        long id,
        CaseAction action,
        Func<Case, DateTimeOffset, Task<string?>> apply,
        CancellationToken cancellationToken,
        CaseEventType eventType = CaseEventType.StatusChange)
    {
        await using var transaction = await db.BeginTransactionIfRelationalAsync(cancellationToken);
        var scope = await LoadScopeAsync(cancellationToken);
        var c = await Visible(WithSheets(WithRefs()).Include(x => x.Alerts).AsSplitQuery(), scope).SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw CaseErrors.NotFound();

        var now = clock.GetUtcNow();
        if (!IsAllowed(c, action, scope, now))
        {
            throw CaseErrors.InvalidTransition();
        }

        // Read before apply: a decline clears the technician; Edit may move the status itself.
        var technicianBefore = c.AssignedTechnicianId;
        var statusBefore = c.Status;
        var emergencyBefore = c.EmergencyAt is not null;
        var rule = CaseTransitions.Find(action, scope.Role, c.Status)!;
        var reason = await apply(c, now);

        c.Status = rule.To ?? c.Status;
        if (emergencyBefore && c.EmergencyAt is null)
        {
            eventType = CaseEventType.NotAnEmergency; // K04, from the Edit form
        }

        // Leader 09/12: a reassign before anyone took the work keeps the status, but the timeline must show the new technician.
        var kept = action is CaseAction.AddLog or CaseAction.Reassign
            || eventType is CaseEventType.DeadlineMoved or CaseEventType.NotAnEmergency;
        if (c.Status != statusBefore || kept)
        {
            c.History.Add(new CaseStatusHistory
            {
                NewStatus = c.Status,
                ChangedById = scope.UserId,
                ChangedAt = now,
                EventType = eventType,
                Reason = reason,
            });
        }

        // 01/12: every step of every role goes to the audit log (who, which case, from and to which status). Not the
        // reason: the Administrator reads this log but never what people write on a case (BR-11).
        audit.Record(AuditTarget.Case, c.Id, AuditOperation.Action,
            new { Code = Case.CodeOf(c.Id), Status = statusBefore.ToString() },
            new { Code = Case.CodeOf(c.Id), Action = action.ToString(), Status = c.Status.ToString() });

        await NotifyAsync(c, action, reason, technicianBefore, cancellationToken);
        db.Touch(c);
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        // Not through Visible: a technician who declines gets this answer, then no longer sees the case.
        return await DetailAsync(WithDetail().AsNoTracking(), id, scope, cancellationToken);
    }

    // ----- notifications (SRS 5.4.2, in-app only) ---------------------------------------------------------------

    /// <summary>The requester and every follower (meeting 07/11).</summary>
    private static long[] CustomersOf(Case c) =>
        [.. (c.RequestingCustomerId is { } r ? new[] { r } : []), .. c.Followers.Select(f => f.CustomerId)];

    /// <summary>
    /// Leader 09/12: a declined preventive work order is given to someone else here, but the asset row of the plan still
    /// names the technician who declined, so the next work order would go to them again. Tell the staff where to change
    /// it for good. Empty when it is not a preventive work order or the row names someone else.
    /// </summary>
    private async Task<string> PlanRowHintAsync(Case c, long? decliningTechnicianId, CancellationToken cancellationToken)
    {
        if (c.TriggerWorkOrderId is not { } detailId || decliningTechnicianId is not { } technicianId)
        {
            return string.Empty;
        }

        var planName = await db.MaintenanceWorkOrderAssets
            .Where(r => r.WorkOrderDetailId == detailId && r.AssetId == c.AssetId && r.TechnicianId == technicianId)
            .Select(r => r.WorkOrderDetail.Trigger.Name)
            .FirstOrDefaultAsync(cancellationToken);
        return planName is null
            ? string.Empty
            : $" The asset row in plan \"{planName}\" still names this technician: change it in the plan if the next work orders should go to someone else too (the plan then goes back for approval).";
    }

    /// <summary>Who hears about each arrow. The person who acted is never notified (NotificationService skips them).</summary>
    private async Task NotifyAsync(
        Case c, CaseAction action, string? reason, long? technicianBefore, CancellationToken cancellationToken)
    {
        var code = Case.CodeOf(c.Id);
        var customer = CustomersOf(c);
        var technician = c.AssignedTechnicianId is { } technicianId ? new[] { technicianId } : [];
        var staffOfBuilding = await StaffOfBuildingAsync(c.Room.Floor.BuildingId, cancellationToken);

        if (technicianBefore is not null && c.AssignedTechnicianId is null && action != CaseAction.Decline)
        {
            // DropInactiveTechnician: reopened or continued, but the technician is no longer active.
            notifications.Send(staffOfBuilding,
                $"{code} \"{c.Title}\" has no technician: the last one is no longer active. Assign someone else.", c.Id);
        }

        switch (action)
        {
            case CaseAction.Approve:
                notifications.Send(customer, $"{code} \"{c.Title}\" was approved and given to a technician.", c.Id);
                notifications.Send(technician, CaseMapper.IsEmergencyFlow(c)
                    ? $"EMERGENCY {code} \"{c.Title}\" in {c.Room.Floor.DisplayName}, {c.Room.RoomNumber} was assigned to you. Accept it now."
                    : $"{code} \"{c.Title}\" was assigned to you.", c.Id);
                break;
            case CaseAction.Reject:
                notifications.Send(customer, $"{code} \"{c.Title}\" was rejected. {reason}", c.Id);
                break;
            case CaseAction.Accept:
                // 5.4.2: the staff member who approved it.
                notifications.Send(StaffInCharge(c, staffOfBuilding), $"{c.Technician?.FullName} accepted {code}.", c.Id);
                break;
            case CaseAction.Decline:
                notifications.Send(staffOfBuilding,
                    $"A technician declined {code}: {reason} Choose someone else with Edit."
                    + await PlanRowHintAsync(c, technicianBefore, cancellationToken), c.Id);
                break;
            case CaseAction.Hold:
                notifications.Send([.. staffOfBuilding, .. customer], $"{code} \"{c.Title}\" is on hold. {reason}", c.Id);
                break;
            case CaseAction.Complete:
                notifications.Send(staffOfBuilding, $"{code} \"{c.Title}\" is done and waits for your check.", c.Id);
                break;
            case CaseAction.AcceptNotFixed:
                notifications.Send([.. technician, .. customer], $"{code} \"{c.Title}\" was reopened: {reason}", c.Id);
                break;
            case CaseAction.ExtendDue:
                notifications.Send([.. technician, .. customer], $"{code} \"{c.Title}\": {reason}", c.Id);
                break;
            case CaseAction.ReportNotFixed:
                notifications.Send(staffOfBuilding, $"{code} \"{c.Title}\": the customer says it is not fixed. Reopen it or answer.", c.Id);
                break;
            case CaseAction.DeclineNotFixed:
                notifications.Send(customer, $"{code} \"{c.Title}\": {reason}", c.Id);
                break;
            case CaseAction.Cancel:
                long[] involved = [.. customer, .. (c.StaffId is null ? [] : StaffInCharge(c, staffOfBuilding)), .. (technicianBefore is { } t ? new[] { t } : [])];
                notifications.Send(involved, $"{code} \"{c.Title}\" was cancelled: {reason}", c.Id);
                break;
            case CaseAction.Edit:
                // EditAsync tells the people concerned itself (who it is depends on what changed).
                break;
            default:
                NotifyEmergency(c, action, staffOfBuilding);
                break;
        }
    }

    /// <summary>Every active staff member assigned to the building (there is no shared queue, N11).</summary>
    private async Task<List<long>> StaffOfBuildingAsync(long buildingId, CancellationToken cancellationToken) =>
        await db.StaffBuildingAssignments
            .Where(a => a.BuildingId == buildingId && a.Staff.Status == UserStatus.Active)
            .Select(a => a.StaffId)
            .ToListAsync(cancellationToken);

    // ----- rules ------------------------------------------------------------------------------------------------

    /// <summary>State machine row + emergency rule + "is this case mine to act on" (B3) + the extra conditions of a few actions.</summary>
    private static bool IsAllowed(Case c, CaseAction action, Scope scope, DateTimeOffset now)
    {
        if (CaseTransitions.Find(action, scope.Role, c.Status) is null)
        {
            return false;
        }

        var emergency = CaseMapper.IsEmergencyFlow(c);
        // A follower only reads the case: acting needs the requester (meeting 07/11).
        var involved = scope.Role switch
        {
            UserRole.Customer => c.RequestingCustomerId == scope.UserId,
            UserRole.Staff => scope.BuildingIds.Contains(c.Room.Floor.BuildingId),
            UserRole.Technician => c.AssignedTechnicianId == scope.UserId,
            _ => false,
        };
        if (!involved)
        {
            return false;
        }

        var reopenable = c.ClosedAt is { } closedAt && now - closedAt <= ReopenWindow && StillInUse(c);
        return action switch
        {
            // Not a case that goes on in another one; again after it was reopened and closed (audit 22/12).
            CaseAction.Rate => c.NextCase is null && (c.Rating is null || c.Rating.RatedAt < c.ClosedAt),
            // A work order is done when every checklist item has a result (F2); an incident whenever the technician says so.
            CaseAction.Complete => !c.IsPreventive || c.Tasks.All(t => t.Status != CaseTaskStatus.Pending),
            CaseAction.SetTaskThirdParty => c.Tasks.Count > 0,
            // Meeting note 18/11: a closed case is reopened within 7 days, never one closed by a reassign (its work
            // goes on in the new case).
            CaseAction.Reopen => reopenable && c.NextCase is null,
            // O09: only before the deadline passes.
            CaseAction.ExtendDue => c.DueAt is { } due && now < due,
            CaseAction.ReportNotFixed => c.OpenNotFixedReport is null && reopenable && c.NextCase is null,
            CaseAction.AcceptNotFixed => c.OpenNotFixedReport is not null && c.NextCase is null && StillInUse(c),
            CaseAction.DeclineNotFixed => c.OpenNotFixedReport is not null,
            // F5: while the case waits for the staff's decision or an outside party, the technician does not resume it.
            CaseAction.Resume => c.HoldReason is not (HoldReason.WaitingStaffDecision or HoldReason.WaitingThirdParty),
            CaseAction.RequestDecision => !c.IsPreventive,
            CaseAction.Outsource => !(c.Status == CaseStatus.OnHold && c.HoldReason == HoldReason.WaitingThirdParty),
            CaseAction.Acknowledge => emergency && c.AcknowledgedAt is null,
            CaseAction.AddLog => emergency,
            CaseAction.WriteIncidentReport => emergency && c.EmergencyAt is not null,
            _ => true,
        };
    }

    /// <summary>
    /// Audit 22/12: a closed case does not stop its asset from being retired or its room from being deleted; after that
    /// there is nothing left to repair, so the case stays closed.
    /// </summary>
    private static bool StillInUse(Case c) =>
        c.Asset?.RetiredAt is null && c.Room.DeletedAt is null && c.Room.Floor.DeletedAt is null
        && c.Room.Floor.Building.DeletedAt is null;

    private static List<CaseAction> AllowedActions(Case c, Scope scope, DateTimeOffset now) =>
        Enum.GetValues<CaseAction>().Where(a => IsAllowed(c, a, scope, now)).ToList();

    private sealed record Scope(long UserId, UserRole Role, IReadOnlyList<long> BuildingIds);

    private async Task<Scope> LoadScopeAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.Id;
        var role = currentUser.Role;
        IReadOnlyList<long> buildingIds = role switch
        {
            UserRole.Staff => await db.StaffBuildingAssignments
                .Where(a => a.StaffId == userId).Select(a => a.BuildingId).ToListAsync(cancellationToken),
            UserRole.Manager => await db.ManagerBuildingAssignments
                .Where(a => a.ManagerId == userId).Select(a => a.BuildingId).ToListAsync(cancellationToken),
            _ => [],
        };
        return new Scope(userId, role, buildingIds);
    }

    /// <summary>Data scope (B3): which cases may this caller see at all? Admin sees none (BR-11).</summary>
    private static IQueryable<Case> Visible(IQueryable<Case> query, Scope scope)
    {
        var userId = scope.UserId;
        var buildingIds = scope.BuildingIds;
        return scope.Role switch
        {
            // Own requests and the cases the customer follows (meeting 07/11).
            UserRole.Customer => query.Where(c => c.RequestingCustomerId == userId || c.Followers.Any(f => f.CustomerId == userId)),
            UserRole.Staff or UserRole.Manager => query.Where(c => buildingIds.Contains(c.Room.Floor.BuildingId)),
            // Only the technician on it: after a decline or a reassign it is someone else's work (audit 22/12).
            UserRole.Technician => query.Where(c => c.AssignedTechnicianId == userId),
            _ => query.Where(_ => false),
        };
    }

    private IQueryable<Case> WithRefs() => db.Cases
        .Include(c => c.Room).ThenInclude(r => r.Floor).ThenInclude(f => f.Building)
        .Include(c => c.Category)
        .Include(c => c.Asset).ThenInclude(a => a!.Type).ThenInclude(t => t.Category)
        .Include(c => c.Priority)
        .Include(c => c.Customer)
        .Include(c => c.Staff)
        .Include(c => c.Technician)
        .Include(c => c.TriggerWorkOrder)
        .Include(c => c.Tasks)
        .Include(c => c.Followers)
        .Include(c => c.Costs);

    /// <summary>What the rules (IsAllowed) and the detail page read besides the list's columns.</summary>
    private static IQueryable<Case> WithSheets(IQueryable<Case> query) => query
        .Include(c => c.NextCase)
        .Include(c => c.OutsideRequests)
        .Include(c => c.NotFixedReports)
        .Include(c => c.IncidentReport)
        .Include(c => c.Rating);

    private IQueryable<Case> WithDetail() => WithSheets(WithRefs())
        .Include(c => c.Asset)
        .Include(c => c.Images)
        .Include(c => c.History).ThenInclude(h => h.ChangedBy)
        .Include(c => c.Rejections).ThenInclude(r => r.Technician)
        .Include(c => c.Tasks).ThenInclude(t => t.Notes)
        .Include(c => c.Tasks).ThenInclude(t => t.Images)
        .Include(c => c.Followers).ThenInclude(f => f.Customer)
        .AsSplitQuery();

    /// <summary>Uploads each data URL to storage (validated already) and links it to the case.</summary>
    private async Task AddPhotosAsync(Case c, CaseImageKind kind, IEnumerable<string> photos, CancellationToken cancellationToken)
    {
        foreach (var photo in photos)
        {
            var path = await storage.SaveAsync(PhotoFolder, DataUrl.ParseImage(photo), cancellationToken);
            c.Images.Add(new CaseImage { Kind = kind, Image = path });
        }
    }

}
