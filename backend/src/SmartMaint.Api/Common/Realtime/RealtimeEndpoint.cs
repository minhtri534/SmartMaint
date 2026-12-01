using System.Globalization;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Common.Realtime;

/// <summary>
/// The WebSocket endpoint <c>GET /api/realtime</c> (upgraded to a WebSocket).
/// <list type="number">
/// <item>The client connects with its JWT: <c>wss://api.../api/realtime?access_token=...</c> (a browser WebSocket
/// cannot send an Authorization header, so the token goes in the query string; JwtBearer reads it there).</item>
/// <item>The server accepts, remembers the socket in <see cref="ConnectionRegistry"/> and says "hello".</item>
/// <item>The server only pushes. The client may send "ping" and gets "pong"; anything else is ignored.</item>
/// <item>When the client closes (or the network drops) the socket is forgotten. The client reconnects by itself.</item>
/// </list>
/// </summary>
public static class RealtimeEndpoint
{
    public const string Path = "/api/realtime";

    public static WebApplication MapRealtime(this WebApplication app)
    {
        // Browsers send an Origin header: only the web app's origins (same list as CORS) may open a socket.
        // The phone app sends none and is let through; the JWT is checked either way.
        var options = new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) };
        foreach (var origin in app.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        {
            options.AllowedOrigins.Add(origin);
        }

        app.UseWebSockets(options);
        // Needs a signed-in user like every endpoint (fallback policy); a password change still pending is fine.
        app.Map(Path, HandleAsync).RequireAuthorization();
        return app;
    }

    /// <summary>How long the caller's JWT is still valid (claim "exp", Unix seconds); null when there is no such claim.</summary>
    public static TimeSpan? TimeLeft(ClaimsPrincipal user, DateTimeOffset now) =>
        long.TryParse(user.FindFirst("exp")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var exp)
            ? DateTimeOffset.FromUnixTimeSeconds(exp) - now
            : null;

    private static async Task HandleAsync(
        HttpContext context, ConnectionRegistry registry, ICurrentUser currentUser, AppDbContext db, TimeProvider clock)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("Open this address with a WebSocket.");
            return;
        }

        // The token is only checked here, at the start: a deactivated account whose token has not expired yet, or a
        // token about to expire, must not keep a socket that tells it about cases.
        var timeLeft = TimeLeft(context.User, clock.GetUtcNow());
        var active = await db.Accounts.AsNoTracking()
            .AnyAsync(a => a.Id == currentUser.Id && a.Status == UserStatus.Active, context.RequestAborted);
        if (!active || timeLeft <= TimeSpan.Zero)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var connection = new RealtimeConnection(currentUser.Id, currentUser.Role, socket);
        registry.Add(connection);
        var stop = context.RequestAborted;

        // Close the socket when the token expires; the client reconnects with its new token (or signs out on 401).
        using var expiry = new CancellationTokenSource(timeLeft ?? Timeout.InfiniteTimeSpan, clock);
        await using var onExpiry = expiry.Token.Register(
            () => _ = registry.CloseAsync(connection, "token expired", CancellationToken.None));
        try
        {
            await registry.SendAsync(connection, new RealtimeMessage(RealtimeTypes.Hello, new { userId = connection.UserId }), stop);
            await ReceiveUntilClosedAsync(registry, connection, stop);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // the client went away without a close message
        }
        finally
        {
            registry.Remove(connection);
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                try
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
                }
                catch (WebSocketException)
                {
                }
            }
        }
    }

    private static async Task ReceiveUntilClosedAsync(
        ConnectionRegistry registry, RealtimeConnection connection, CancellationToken stop)
    {
        var buffer = new byte[1024];
        while (connection.Socket.State == WebSocketState.Open)
        {
            var result = await connection.Socket.ReceiveAsync(buffer, stop);
            if (result.MessageType == WebSocketMessageType.Close) return;
            if (result.MessageType == WebSocketMessageType.Text && result.EndOfMessage &&
                Encoding.UTF8.GetString(buffer, 0, result.Count).Trim() == "ping")
            {
                await registry.SendAsync(connection, new RealtimeMessage(RealtimeTypes.Pong), stop);
            }
        }
    }
}
