using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Common.Realtime;

/// <summary>One open WebSocket: who is on it. A user can have several (web tab + phone).</summary>
public sealed class RealtimeConnection(long userId, UserRole role, WebSocket socket)
{
    public Guid Id { get; } = Guid.NewGuid();
    public long UserId { get; } = userId;
    public UserRole Role { get; } = role;
    public WebSocket Socket { get; } = socket;

    /// <summary>A WebSocket allows one send at a time; this lock queues the others.</summary>
    public SemaphoreSlim SendLock { get; } = new(1, 1);
}

/// <summary>
/// The list of every open WebSocket of this API instance (Railway runs one instance, so one list is enough).
/// The endpoint adds / removes connections; the publisher sends to the connections of the users who should know.
/// </summary>
public sealed class ConnectionRegistry(ILogger<ConnectionRegistry> logger)
{
    /// <summary>Same JSON shape as the API: camelCase, enums as snake_case text.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    private readonly ConcurrentDictionary<Guid, RealtimeConnection> _connections = new();

    public int Count => _connections.Count;

    public void Add(RealtimeConnection connection) => _connections[connection.Id] = connection;

    public void Remove(RealtimeConnection connection) => _connections.TryRemove(connection.Id, out _);

    /// <summary>How many sockets this user has open (tests and logs).</summary>
    public int CountFor(long userId) => _connections.Values.Count(c => c.UserId == userId);

    /// <summary>Sends the message to every open socket of these users. A socket that fails is dropped.</summary>
    public async Task SendToUsersAsync(IEnumerable<long> userIds, RealtimeMessage message, CancellationToken cancellationToken)
    {
        var targets = userIds.ToHashSet();
        if (targets.Count == 0) return;
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, Json));
        foreach (var connection in _connections.Values.Where(c => targets.Contains(c.UserId)))
        {
            await SendAsync(connection, bytes, cancellationToken);
        }
    }

    /// <summary>Sends one message to one socket (the endpoint's "hello" / "pong").</summary>
    public Task SendAsync(RealtimeConnection connection, RealtimeMessage message, CancellationToken cancellationToken) =>
        SendAsync(connection, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, Json)), cancellationToken);

    /// <summary>Closes every socket of this user (account deactivated / password reset), after telling them why.</summary>
    public async Task CloseUserAsync(long userId, CancellationToken cancellationToken)
    {
        foreach (var connection in _connections.Values.Where(c => c.UserId == userId).ToList())
        {
            await CloseAsync(connection, "session ended", cancellationToken);
        }
    }

    /// <summary>
    /// Forgets the socket and sends the close message (status 1008, policy). Takes the send lock: a WebSocket refuses a
    /// close while a send is still running.
    /// </summary>
    public async Task CloseAsync(RealtimeConnection connection, string reason, CancellationToken cancellationToken)
    {
        Remove(connection);
        try
        {
            await connection.SendLock.WaitAsync(cancellationToken);
            try
            {
                if (connection.Socket.State == WebSocketState.Open)
                {
                    await connection.Socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, reason, cancellationToken);
                }
            }
            finally
            {
                connection.SendLock.Release();
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException
                                      or InvalidOperationException)
        {
            // already gone
        }
    }

    private async Task SendAsync(RealtimeConnection connection, byte[] bytes, CancellationToken cancellationToken)
    {
        if (connection.Socket.State != WebSocketState.Open)
        {
            Remove(connection);
            return;
        }

        await connection.SendLock.WaitAsync(cancellationToken);
        try
        {
            await connection.Socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
        }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException)
        {
            // InvalidOperationException: the socket started closing meanwhile.
            logger.LogDebug("Dropping realtime connection {Id}: {Message}", connection.Id, e.Message);
            Remove(connection);
        }
        finally
        {
            connection.SendLock.Release();
        }
    }
}
