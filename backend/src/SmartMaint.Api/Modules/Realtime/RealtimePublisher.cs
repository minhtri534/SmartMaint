using SmartMaint.Api.Common.Realtime;

namespace SmartMaint.Api.Modules.Realtime;

/// <summary>
/// Sends what <see cref="RealtimeQueue"/> collected to the open WebSockets. Turns one batch of changes into messages:
/// <list type="bullet">
/// <item>each new notification → its user ("notification");</item>
/// <item>each changed case → everyone who can see it ("case.changed"), and the technician just taken off it;</item>
/// <item>each changed change list → its writer and reviewers ("asset_change.changed");</item>
/// <item>each deactivated / reset account → "session.ended", then its sockets are closed;</item>
/// <item>each password changed by its user → its sockets are closed: every device reconnects, and only the one with the
/// new token gets in.</item>
/// </list>
/// </summary>
public sealed class RealtimeSender(ConnectionRegistry registry, RealtimeAudience audience)
{
    public async Task SendAsync(RealtimeChanges changes, CancellationToken cancellationToken)
    {
        foreach (var n in changes.Notifications)
        {
            await registry.SendToUsersAsync(
                [n.UserId],
                new RealtimeMessage(RealtimeTypes.Notification, new { id = n.Id, details = n.Details, sentAt = n.SentAt, caseId = n.CaseId }),
                cancellationToken);
        }

        foreach (var c in await audience.ForCasesAsync(changes.CaseIds, cancellationToken))
        {
            var users = new HashSet<long>(c.UserIds);
            if (changes.FormerCaseUsers.TryGetValue(c.Id, out var former)) users.UnionWith(former);
            await registry.SendToUsersAsync(
                users,
                new RealtimeMessage(RealtimeTypes.CaseChanged, new { id = c.Id, code = c.Code, status = c.Status }),
                cancellationToken);
        }

        foreach (var l in await audience.ForChangeListsAsync(changes.AssetChangeListIds, cancellationToken))
        {
            await registry.SendToUsersAsync(
                l.UserIds,
                new RealtimeMessage(RealtimeTypes.AssetChangeChanged, new { id = l.Id, status = l.Status }),
                cancellationToken);
        }

        foreach (var (userId, reason) in changes.SignOuts)
        {
            // "session.ended" would also sign out the device where the user has just changed the password.
            if (reason != SignOutReason.PasswordChanged)
            {
                await registry.SendToUsersAsync(
                    [userId],
                    new RealtimeMessage(RealtimeTypes.SessionEnded, new
                    {
                        reason = reason == SignOutReason.AccountDeactivated ? "account_deactivated" : "password_reset",
                    }),
                    cancellationToken);
            }

            await registry.CloseUserAsync(userId, cancellationToken);
        }
    }
}

/// <summary>Background job: reads the queue for the life of the app and sends each batch (one DB scope per batch).</summary>
public sealed class RealtimePublisher(
    RealtimeQueue queue, ConnectionRegistry registry, IServiceScopeFactory scopes, ILogger<RealtimePublisher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var changes in queue.ReadAllAsync(stoppingToken))
        {
            // Nobody connected: nothing to look up.
            if (registry.Count == 0) continue;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RealtimeSender>().SendAsync(changes, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // A push that fails is not an error for the user: the next load of the page shows the change anyway.
                logger.LogWarning(e, "Realtime push failed");
            }
        }
    }
}
