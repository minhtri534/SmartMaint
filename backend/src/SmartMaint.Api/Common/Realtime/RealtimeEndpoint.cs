using System.Net.WebSockets;
using System.Text;
using SmartMaint.Api.Common.Security;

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

    private static async Task HandleAsync(HttpContext context, ConnectionRegistry registry, ICurrentUser currentUser)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("Open this address with a WebSocket.");
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var connection = new RealtimeConnection(currentUser.Id, currentUser.Role, socket);
        registry.Add(connection);
        var stop = context.RequestAborted;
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
