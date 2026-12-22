using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Maintenance.Dtos;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit;

namespace SmartMaint.Api.Modules.Maintenance;

/// <summary>
/// F2 checklist templates (ERD: CaseChecklists + ChecklistTasks), kept by the staff (the manager reads them). A plan copies
/// the items into every work order it makes, so editing a template never changes work orders already made. It would change
/// the next ones, so a checklist a manager approved with a plan (or is about to) cannot be edited: the staff save a copy
/// and choose it on their plan, which goes through approval (audit 22/12).
/// </summary>
public interface IChecklistService
{
    Task<IReadOnlyList<ChecklistResponse>> ListAsync(CancellationToken cancellationToken);

    Task<ChecklistResponse> SaveAsync(long? id, ChecklistRequest request, CancellationToken cancellationToken);

    /// <summary>Only when no plan uses it.</summary>
    Task DeleteAsync(long id, CancellationToken cancellationToken);
}

internal sealed class ChecklistService(AppDbContext db, IAuditService audit) : IChecklistService
{
    /// <summary>Plans in these states run, or run after a yes, with the checklist as it is now.</summary>
    private static readonly TriggerStatus[] Locking = [TriggerStatus.PendingApproval, TriggerStatus.Active, TriggerStatus.Paused];

    public async Task<IReadOnlyList<ChecklistResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var checklists = await db.CaseChecklists.AsNoTracking().Include(c => c.Tasks).OrderBy(c => c.Name).ToListAsync(cancellationToken);
        var uses = (await db.MaintenanceWorkOrderDetails
                .Select(d => new { d.ChecklistId, d.Trigger.Status })
                .ToListAsync(cancellationToken))
            .ToLookup(d => d.ChecklistId, d => d.Status);
        return checklists
            .Select(c => new ChecklistResponse(
                c.Id, c.Name, c.Description,
                c.Tasks.OrderBy(t => t.Id).Select(t => new ChecklistItemResponse(t.Id, t.Name)).ToList(),
                uses[c.Id].Count(), uses[c.Id].Any(s => Locking.Contains(s))))
            .ToList();
    }

    public async Task<ChecklistResponse> SaveAsync(long? id, ChecklistRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await db.CaseChecklists.AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.Id != (id ?? 0), cancellationToken))
        {
            throw MaintenanceErrors.ChecklistNameTaken();
        }

        CaseChecklist checklist;
        if (id is { } existing)
        {
            checklist = await db.CaseChecklists.Include(c => c.Tasks).SingleOrDefaultAsync(c => c.Id == existing, cancellationToken)
                ?? throw MaintenanceErrors.ChecklistNotFound();
            if (await db.MaintenanceWorkOrderDetails.AnyAsync(
                    d => d.ChecklistId == existing && Locking.Contains(d.Trigger.Status), cancellationToken))
            {
                throw MaintenanceErrors.ChecklistLocked();
            }

            db.ChecklistTasks.RemoveRange(checklist.Tasks);
        }
        else
        {
            checklist = new CaseChecklist();
            db.CaseChecklists.Add(checklist);
        }

        checklist.Name = name;
        checklist.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        checklist.Tasks = request.Tasks
            .Select(t => new ChecklistTask { Name = t.Name.Trim() })
            .ToList();
        await db.SaveChangesAsync(cancellationToken);

        // 01/12: audited for every role (the id exists only after the save).
        audit.Record(AuditTarget.Checklist, checklist.Id, id is null ? AuditOperation.Create : AuditOperation.Update, null,
            new { checklist.Id, checklist.Name, Tasks = checklist.Tasks.Count });
        await db.SaveChangesAsync(cancellationToken);

        return (await ListAsync(cancellationToken)).Single(c => c.Id == checklist.Id);
    }

    public async Task DeleteAsync(long id, CancellationToken cancellationToken)
    {
        var checklist = await db.CaseChecklists.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw MaintenanceErrors.ChecklistNotFound();
        var plans = await db.MaintenanceWorkOrderDetails.CountAsync(d => d.ChecklistId == id, cancellationToken);
        if (plans > 0)
        {
            throw MaintenanceErrors.ChecklistInUse(plans);
        }

        db.CaseChecklists.Remove(checklist);
        audit.Record(AuditTarget.Checklist, id, AuditOperation.Delete, new { checklist.Id, checklist.Name }, null);
        await db.SaveChangesAsync(cancellationToken);
    }
}
