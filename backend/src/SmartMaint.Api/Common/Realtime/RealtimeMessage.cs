namespace SmartMaint.Api.Common.Realtime;

/// <summary>
/// One message the server pushes over the WebSocket, sent as JSON text: <c>{"type": "...", "data": {...}}</c>.
/// Messages are small signals: the client reloads what changed through the normal API, so the role checks (RBAC)
/// stay in the API and nothing a user may not see travels over the socket.
/// </summary>
public sealed record RealtimeMessage(string Type, object? Data = null);

/// <summary>The message types (one place, so web and mobile switch on the same strings).</summary>
public static class RealtimeTypes
{
    /// <summary>Right after connecting: <c>{userId}</c>. Tells the client the socket works.</summary>
    public const string Hello = "hello";

    /// <summary>Answer to the client's "ping" text (keeps proxies from closing an idle socket).</summary>
    public const string Pong = "pong";

    /// <summary>A new in-app notification for this user: <c>{id, details, sentAt, caseId}</c>.</summary>
    public const string Notification = "notification";

    /// <summary>A case this user can see changed (status, tasks, costs, photos, people...): <c>{id, code, status}</c>.</summary>
    public const string CaseChanged = "case.changed";

    /// <summary>A change list of floors / rooms / assets changed (saved, sent, approved, rejected): <c>{id, status}</c>.</summary>
    public const string AssetChangeChanged = "asset_change.changed";

    /// <summary>The account was deactivated or its password reset by the administrator: sign out. <c>{reason}</c>.</summary>
    public const string SessionEnded = "session.ended";
}
