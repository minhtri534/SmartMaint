using System.Net.WebSockets;
using Microsoft.Extensions.Logging.Abstractions;
using SmartMaint.Api.Common.Realtime;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Modules.Realtime;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Realtime;

/// <summary>rbac-8: after a password change the sockets opened with the old token close.</summary>
public sealed class PasswordChangedSocketTests
{
    private readonly ConnectionRegistry _registry = new(NullLogger<ConnectionRegistry>.Instance);

    private async Task SendAsync(SignOutReason reason)
    {
        await using var db = TestDbContextFactory.Create();
        var changes = new RealtimeChanges();
        changes.SignOuts.Add((1, reason));
        await new RealtimeSender(_registry, new RealtimeAudience(db)).SendAsync(changes, default);
    }

    private RecordingSocket Open(long userId)
    {
        var socket = new RecordingSocket();
        _registry.Add(new RealtimeConnection(userId, UserRole.Staff, socket));
        return socket;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task PasswordChanged_ClosesEverySocketOfTheUser_WithoutSigningOutTheDeviceThatDidIt()
    {
        var laptop = Open(1);
        var phone = Open(1);

        await SendAsync(SignOutReason.PasswordChanged);

        Assert.Equal((WebSocketState.Closed, WebSocketState.Closed), (laptop.State, phone.State));
        Assert.Equal(0, laptop.Messages + phone.Messages); // no "session.ended"
        Assert.Equal(0, _registry.CountFor(1));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task PasswordChanged_SomeoneElsesSocketStaysOpen()
    {
        var other = Open(2);

        await SendAsync(SignOutReason.PasswordChanged);

        Assert.Equal(WebSocketState.Open, other.State);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task PasswordReset_StillTellsTheDevicesToSignOut()
    {
        var laptop = Open(1);

        await SendAsync(SignOutReason.PasswordReset);

        Assert.Equal(1, laptop.Messages);
        Assert.Equal(WebSocketState.Closed, laptop.State);
    }

    private sealed class RecordingSocket : WebSocket
    {
        private WebSocketState _state = WebSocketState.Open;
        public int Messages { get; private set; }

        public override WebSocketCloseStatus? CloseStatus => null;
        public override string? CloseStatusDescription => null;
        public override WebSocketState State => _state;
        public override string? SubProtocol => null;
        public override void Abort() => _state = WebSocketState.Aborted;

        public override Task CloseAsync(WebSocketCloseStatus status, string? description, CancellationToken cancellationToken) =>
            CloseOutputAsync(status, description, cancellationToken);

        public override Task CloseOutputAsync(WebSocketCloseStatus status, string? description, CancellationToken cancellationToken)
        {
            _state = WebSocketState.Closed;
            return Task.CompletedTask;
        }

        public override void Dispose()
        {
        }

        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
        {
            Messages++;
            return Task.CompletedTask;
        }
    }
}
