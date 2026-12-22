using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SmartMaint.Api.Common.Realtime;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Entities.Maintenance;

namespace SmartMaint.Api.Data.Interceptors;

/// <summary>
/// The one place that notices what should be pushed in real time, so no service has to remember to call anything:
/// before SaveChanges it looks at the changed rows (new notifications, cases and the rows that belong to a case,
/// change lists, accounts deactivated or reset); after the save succeeded it puts the ids on <see cref="RealtimeQueue"/>.
/// Works the same for requests and background jobs (SLA reminders, maintenance work orders, emergency escalation).
/// Inside an explicit transaction (approving a change list) the changes wait for the commit: a client told earlier
/// would reload before the data is visible and keep showing the old state. A rollback drops them.
/// </summary>
public sealed class RealtimeInterceptor(RealtimeQueue queue) : SaveChangesInterceptor, IDbTransactionInterceptor
{
    /// <summary>What a DbContext is saving right now (rows, not ids: new rows get their id only after the save).</summary>
    private sealed class Pending
    {
        public List<Notification> Notifications { get; } = [];
        public HashSet<Case> Cases { get; } = [];
        public HashSet<long> CaseIds { get; } = [];
        public Dictionary<Case, long> FormerTechnicians { get; } = [];
        public HashSet<AssetChangeList> Lists { get; } = [];
        public HashSet<long> ListIds { get; } = [];
        public List<(long, SignOutReason)> SignOuts { get; } = [];
    }

    private readonly ConditionalWeakTable<DbContext, Pending> _pending = new();

    /// <summary>Saved inside a transaction that has not committed yet.</summary>
    private readonly ConditionalWeakTable<DbContext, List<RealtimeChanges>> _held = new();

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) =>
        EndTransaction(eventData.Context, committed: true);

    public Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        EndTransaction(eventData.Context, committed: true);
        return Task.CompletedTask;
    }

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) =>
        EndTransaction(eventData.Context, committed: false);

    public Task TransactionRolledBackAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        EndTransaction(eventData.Context, committed: false);
        return Task.CompletedTask;
    }

    /// <summary>Sends the changes now, or holds them until the open transaction ends.</summary>
    internal void Deliver(DbContext context, RealtimeChanges changes, bool inTransaction)
    {
        if (changes.IsEmpty) return;
        if (!inTransaction)
        {
            queue.Enqueue(changes);
            return;
        }

        lock (_held)
        {
            _held.GetOrCreateValue(context).Add(changes);
        }
    }

    /// <summary>Commit: send what was held. Rollback: forget it.</summary>
    internal void EndTransaction(DbContext? context, bool committed)
    {
        if (context is null) return;
        List<RealtimeChanges>? held;
        lock (_held)
        {
            if (!_held.TryGetValue(context, out held)) return;
            _held.Remove(context);
        }

        if (!committed) return;
        foreach (var changes in held) queue.Enqueue(changes);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Publish(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Publish(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        if (eventData.Context is not null) _pending.Remove(eventData.Context);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null) _pending.Remove(eventData.Context);
        return Task.CompletedTask;
    }

    private void Collect(DbContext? context)
    {
        if (context is null) return;
        var pending = new Pending();
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            switch (entry.Entity)
            {
                case Notification n when entry.State == EntityState.Added:
                    pending.Notifications.Add(n);
                    break;
                case Notification:
                    break; // deleted with its account: the case it was about did not change
                case Case c:
                    pending.Cases.Add(c);
                    var technician = entry.Property(nameof(Case.AssignedTechnicianId));
                    if (entry.State == EntityState.Modified && technician.IsModified &&
                        technician.OriginalValue is long former && former != c.AssignedTechnicianId)
                    {
                        pending.FormerTechnicians[c] = former;
                    }

                    break;
                case AssetChangeList list:
                    pending.Lists.Add(list);
                    break;
                case AssetChangeItem item when item.ListId > 0:
                    pending.ListIds.Add(item.ListId);
                    break;
                case Account account when entry.State == EntityState.Modified:
                    CollectSignOut(entry, account, pending);
                    break;
                default:
                    if (CaseIdOf(context, entry) is { } caseId) pending.CaseIds.Add(caseId);
                    break;
            }
        }

        _pending.AddOrUpdate(context, pending);
    }

    /// <summary>Deactivated, password reset by the administrator, or password changed by the user (new token version).</summary>
    private static void CollectSignOut(EntityEntry entry, Account account, Pending pending)
    {
        var status = entry.Property(nameof(Account.Status));
        if (status.IsModified && (UserStatus)status.OriginalValue! == UserStatus.Active && account.Status != UserStatus.Active)
        {
            pending.SignOuts.Add((account.Id, SignOutReason.AccountDeactivated));
            return;
        }

        var mustChange = entry.Property(nameof(Account.MustChangePassword));
        if (mustChange.IsModified && !(bool)mustChange.OriginalValue! && account.MustChangePassword)
        {
            pending.SignOuts.Add((account.Id, SignOutReason.PasswordReset));
            return;
        }

        if (entry.Property(nameof(Account.TokenVersion)).IsModified)
        {
            pending.SignOuts.Add((account.Id, account.MustChangePassword ? SignOutReason.PasswordReset : SignOutReason.PasswordChanged));
        }
    }

    /// <summary>A row that belongs to a case: it has a CaseId (history, photo, cost, task, follower...), or it belongs
    /// to a task (note, task photo) whose case is found among the tracked tasks.</summary>
    private static long? CaseIdOf(DbContext context, EntityEntry entry)
    {
        long? Read(string name)
        {
            if (entry.Metadata.FindProperty(name) is null) return null;
            var property = entry.Property(name);
            var value = entry.State == EntityState.Deleted ? property.OriginalValue : property.CurrentValue;
            return value is long id && id > 0 ? id : null;
        }

        if (Read("CaseId") is { } caseId) return caseId;
        if (Read("TaskId") is { } taskId)
        {
            return context.ChangeTracker.Entries<CaseTask>().FirstOrDefault(t => t.Entity.Id == taskId)?.Entity.CaseId;
        }

        return null;
    }

    private void Publish(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending)) return;
        _pending.Remove(context);

        var changes = new RealtimeChanges();
        changes.Notifications.AddRange(pending.Notifications.Select(n => new SavedNotification(n.Id, n.UserId, n.Details, n.SentAt, n.CaseId)));
        foreach (var c in pending.Cases) changes.CaseIds.Add(c.Id);
        changes.CaseIds.UnionWith(pending.CaseIds);
        foreach (var (c, former) in pending.FormerTechnicians) changes.FormerCaseUsers[c.Id] = [former];
        foreach (var list in pending.Lists) changes.AssetChangeListIds.Add(list.Id);
        changes.AssetChangeListIds.UnionWith(pending.ListIds);
        changes.SignOuts.AddRange(pending.SignOuts);
        Deliver(context, changes, inTransaction: context.Database.CurrentTransaction is not null);
    }
}
