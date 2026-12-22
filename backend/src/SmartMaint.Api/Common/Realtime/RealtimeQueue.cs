using System.Threading.Channels;

namespace SmartMaint.Api.Common.Realtime;

/// <summary>A new notification row, as saved.</summary>
public sealed record SavedNotification(long Id, long UserId, string Details, DateTimeOffset SentAt, long? CaseId);

/// <summary>Why a user's open sessions end.</summary>
public enum SignOutReason
{
    AccountDeactivated,
    PasswordReset,

    /// <summary>The user changed the password: only the sockets close, the device that did it comes back with its new token.</summary>
    PasswordChanged,
}

/// <summary>
/// What one SaveChanges changed that someone may want to see at once. Filled by
/// <c>Data/Interceptors/RealtimeInterceptor</c> after the save succeeded, sent by <c>Modules/Realtime/RealtimePublisher</c>.
/// </summary>
public sealed class RealtimeChanges
{
    public List<SavedNotification> Notifications { get; } = [];

    /// <summary>Cases that changed (the case row, or a row that belongs to it: history, task, cost, photo...).</summary>
    public HashSet<long> CaseIds { get; } = [];

    /// <summary>
    /// Users who could see a case before this save but maybe not after it (the technician taken off the job):
    /// they are told once more so their list drops the case.
    /// </summary>
    public Dictionary<long, HashSet<long>> FormerCaseUsers { get; } = [];

    public HashSet<long> AssetChangeListIds { get; } = [];

    public List<(long UserId, SignOutReason Reason)> SignOuts { get; } = [];

    public bool IsEmpty =>
        Notifications.Count == 0 && CaseIds.Count == 0 && AssetChangeListIds.Count == 0 && SignOuts.Count == 0;
}

/// <summary>
/// Hands the changes from the request (or background job) that saved them to the publisher, which sends them in the
/// background so the request does not wait for the sockets.
/// </summary>
public sealed class RealtimeQueue
{
    private readonly Channel<RealtimeChanges> _channel = Channel.CreateUnbounded<RealtimeChanges>(
        new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(RealtimeChanges changes)
    {
        if (!changes.IsEmpty) _channel.Writer.TryWrite(changes);
    }

    public IAsyncEnumerable<RealtimeChanges> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);

    /// <summary>Tests: what is waiting.</summary>
    public bool TryRead(out RealtimeChanges? changes) => _channel.Reader.TryRead(out changes);
}
