using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SmartMaint.Api.Common.Realtime;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Realtime;
using SmartMaint.UnitTests.Common;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Realtime;

/// <summary>
/// Realtime push (01/12): what a save puts on the queue (RealtimeInterceptor), who is told (RealtimeAudience) and how the
/// socket list sends (ConnectionRegistry). Uses the Cases world: building A has Staff + Manager, building B has StaffB.
/// </summary>
public sealed class RealtimeTests : CaseTestBase
{
    private RealtimeAudience Audience => new(Db);

    /// <summary>Everything queued since the last call, merged.</summary>
    private RealtimeChanges Drain()
    {
        var all = new RealtimeChanges();
        while (Realtime.TryRead(out var batch) && batch is not null)
        {
            all.Notifications.AddRange(batch.Notifications);
            all.CaseIds.UnionWith(batch.CaseIds);
            all.AssetChangeListIds.UnionWith(batch.AssetChangeListIds);
            all.SignOuts.AddRange(batch.SignOuts);
            foreach (var (id, users) in batch.FormerCaseUsers) all.FormerCaseUsers[id] = users;
        }

        return all;
    }

    // ----- RealtimeInterceptor --------------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Save_ApproveCase_QueuesTheCaseAndTheNotifications()
    {
        var id = (await NewCaseAsync()).Id;
        Drain();

        As(Staff);
        await Sut.ApproveAsync(id, Approval(), default);

        var changes = Drain();
        Assert.Contains(id, changes.CaseIds);
        Assert.Contains(changes.Notifications, n => n.UserId == Customer.Id && n.Details.Contains(Case.CodeOf(id)));
        Assert.Contains(changes.Notifications, n => n.UserId == Technician.Id);
        Assert.All(changes.Notifications, n => Assert.True(n.Id > 0));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Save_OnlyARatingOfTheCase_QueuesTheCase()
    {
        var id = await CaseAtAsync(CaseStatus.Closed);
        Drain();

        As(Customer);
        await Sut.RateAsync(id, new RateCaseRequest(5, null), default); // the case row itself does not change

        Assert.Contains(id, Drain().CaseIds);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Save_NothingRealtimeChanged_QueuesNothing()
    {
        Drain();

        var building = Db.Buildings.First();
        building.Name = "Tower A (renamed)";
        await Db.SaveChangesAsync();

        Assert.True(Drain().IsEmpty);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Save_AccountDeactivated_QueuesSignOut()
    {
        Drain();

        Technician2.Status = UserStatus.Deactivated;
        await Db.SaveChangesAsync();

        var signOut = Assert.Single(Drain().SignOuts);
        Assert.Equal((Technician2.Id, SignOutReason.AccountDeactivated), signOut);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Save_PasswordResetAndOwnPasswordChange_AreToldApart()
    {
        Drain();

        Customer2.ChangePassword("new-hash");
        await Db.SaveChangesAsync();
        Assert.Equal((Customer2.Id, SignOutReason.PasswordChanged), Assert.Single(Drain().SignOuts));

        Customer2.ResetPassword("temporary-hash");
        await Db.SaveChangesAsync();
        Assert.Equal((Customer2.Id, SignOutReason.PasswordReset), Assert.Single(Drain().SignOuts));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Save_TechnicianTakenOff_TheFormerTechnicianIsToldOnce()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        Drain();

        var edit = await EditOfAsync(id);
        await Sut.EditAsync(id, edit, default);
        var c = Db.Cases.Single(x => x.Id == id);
        c.AssignedTechnicianId = Technician2.Id;
        await Db.SaveChangesAsync();

        var changes = Drain();
        Assert.Contains(id, changes.CaseIds);
        Assert.Equal([Technician.Id], changes.FormerCaseUsers[id]);
    }

    // ----- Transactions: send after the commit, never on a rollback ------------------------------------------------

    private static RealtimeChanges CaseChange(long id)
    {
        var changes = new RealtimeChanges();
        changes.CaseIds.Add(id);
        return changes;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void Transaction_ChangesWaitForTheCommit()
    {
        Drain();
        var interceptor = new SmartMaint.Api.Data.Interceptors.RealtimeInterceptor(Realtime);

        interceptor.Deliver(Db, CaseChange(1), inTransaction: true);
        interceptor.Deliver(Db, CaseChange(2), inTransaction: true);
        Assert.True(Drain().IsEmpty);

        interceptor.EndTransaction(Db, committed: true);
        Assert.Equal(new HashSet<long> { 1, 2 }, Drain().CaseIds);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void Transaction_RolledBack_NothingIsSent()
    {
        Drain();
        var interceptor = new SmartMaint.Api.Data.Interceptors.RealtimeInterceptor(Realtime);

        interceptor.Deliver(Db, CaseChange(1), inTransaction: true);
        interceptor.EndTransaction(Db, committed: false);
        interceptor.EndTransaction(Db, committed: true);

        Assert.True(Drain().IsEmpty);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void Transaction_NoneOpen_SentAtOnce_EmptyNeverQueued()
    {
        Drain();
        var interceptor = new SmartMaint.Api.Data.Interceptors.RealtimeInterceptor(Realtime);

        interceptor.Deliver(Db, new RealtimeChanges(), inTransaction: false);
        Assert.True(Drain().IsEmpty);

        interceptor.Deliver(Db, CaseChange(3), inTransaction: false);
        Assert.Equal([3], Drain().CaseIds);
    }

    // ----- RealtimeEndpoint.TimeLeft: the socket closes when the token expires --------------------------------------

    private static System.Security.Claims.ClaimsPrincipal UserWithExp(string? exp) => new(new System.Security.Claims.ClaimsIdentity(
        exp is null ? [] : [new System.Security.Claims.Claim("exp", exp)], "test"));

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void TimeLeft_TokenValidForAnHour()
    {
        var now = Clock.GetUtcNow();
        var exp = now.AddHours(1).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(TimeSpan.FromHours(1), RealtimeEndpoint.TimeLeft(UserWithExp(exp), now));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void TimeLeft_NoOrBadExpClaim_IsNull()
    {
        Assert.Null(RealtimeEndpoint.TimeLeft(UserWithExp(null), Clock.GetUtcNow()));
        Assert.Null(RealtimeEndpoint.TimeLeft(UserWithExp("soon"), Clock.GetUtcNow()));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void TimeLeft_ExpiringNow_IsZero()
    {
        var now = Clock.GetUtcNow();
        var exp = now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(TimeSpan.Zero, RealtimeEndpoint.TimeLeft(UserWithExp(exp), now));
    }

    // ----- RealtimeAudience -----------------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task CaseAudience_IsWhoCanSeeTheCase()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);

        var audience = Assert.Single(await Audience.ForCasesAsync([id], default));

        Assert.Equal(Case.CodeOf(id), audience.Code);
        Assert.Equal(CaseStatus.Approved, audience.Status);
        Assert.Equal(new HashSet<long> { Customer.Id, Technician.Id, Staff.Id, Manager.Id }, audience.UserIds.ToHashSet());
        Assert.DoesNotContain(StaffB.Id, audience.UserIds);
        Assert.DoesNotContain(CustomerB.Id, audience.UserIds);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task CaseAudience_UnknownCase_NobodyIsTold()
    {
        Assert.Empty(await Audience.ForCasesAsync([999_999], default));
        Assert.Empty(await Audience.ForCasesAsync([], default));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task CaseAudience_IncludesFollowersButNotTheTechnicianWhoDeclined()
    {
        var id = await CaseAtAsync(CaseStatus.Approved);
        As(Staff);
        await Sut.SetFollowersAsync(id, new SetFollowersRequest([Customer2.Id]), default);
        As(Technician);
        await Sut.DeclineAsync(id, new ReasonRequest("Not my specialty, sorry."), default);

        var audience = Assert.Single(await Audience.ForCasesAsync([id], default));

        Assert.Contains(Customer2.Id, audience.UserIds);
        Assert.DoesNotContain(Technician.Id, audience.UserIds); // audit 22/12: the case is no longer theirs to read
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task ChangeListAudience_SentList_WriterAndTheManagersOfTheBuildingItTouches()
    {
        await ManagerOfBuildingBAsync();
        var list = await ChangeListAsync(AssetChangeListStatus.Pending);

        var audience = Assert.Single(await Audience.ForChangeListsAsync([list.Id], default));

        // the line names a floor of Tower A: the manager of Office B is not told
        Assert.Equal(new HashSet<long> { Staff.Id, Manager.Id }, audience.UserIds.ToHashSet());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task ChangeListAudience_ListThatOnlyAddsABuilding_EveryActiveManager()
    {
        var other = await ManagerOfBuildingBAsync();
        var list = await ChangeListAsync(AssetChangeListStatus.Pending, new AssetChangeItem
        {
            Position = 1, Kind = AssetChangeKind.AddBuilding, Key = "n1", Name = "Tower C",
        });

        var audience = Assert.Single(await Audience.ForChangeListsAsync([list.Id], default));

        Assert.Equal(new HashSet<long> { Staff.Id, Manager.Id, other.Id }, audience.UserIds.ToHashSet());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task ChangeListAudience_UnknownList_IsNobody() =>
        Assert.Empty(await Audience.ForChangeListsAsync([9999], default));

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task ChangeListAudience_Draft_OnlyTheWriter()
    {
        var list = await ChangeListAsync(AssetChangeListStatus.Draft);

        var audience = Assert.Single(await Audience.ForChangeListsAsync([list.Id], default));

        Assert.Equal(new HashSet<long> { Staff.Id }, audience.UserIds.ToHashSet());
        Assert.Contains(list.Id, Drain().AssetChangeListIds);
    }

    private async Task<Manager> ManagerOfBuildingBAsync()
    {
        var manager = new Manager("managerb", "managerb", "hash", false);
        Db.Managers.Add(manager);
        await Db.SaveChangesAsync();
        Db.ManagerBuildingAssignments.Add(new ManagerBuildingAssignment
        {
            ManagerId = manager.Id, BuildingId = Db.Floors.Single(f => f.Id == RoomB.FloorId).BuildingId,
        });
        await Db.SaveChangesAsync();
        return manager;
    }

    /// <summary>By default one line: a new room on the floor of room A.</summary>
    private async Task<AssetChangeList> ChangeListAsync(AssetChangeListStatus status, AssetChangeItem? line = null)
    {
        var list = new AssetChangeList
        {
            Title = "New rooms on floor 5",
            Status = status,
            StaffId = Staff.Id,
            Items =
            [
                line ?? new AssetChangeItem { Position = 1, Kind = AssetChangeKind.AddRoom, Key = "n1", FloorId = RoomA.FloorId, Name = "503" },
            ],
        };
        Db.AssetChangeLists.Add(list);
        await Db.SaveChangesAsync();
        return list;
    }

    // ----- ConnectionRegistry ---------------------------------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Registry_SendsOnlyToTheUsersSockets()
    {
        var registry = new ConnectionRegistry(NullLogger<ConnectionRegistry>.Instance);
        var phone = new FakeSocket();
        var browser = new FakeSocket();
        var someoneElse = new FakeSocket();
        registry.Add(new RealtimeConnection(1, UserRole.Customer, phone));
        registry.Add(new RealtimeConnection(1, UserRole.Customer, browser));
        registry.Add(new RealtimeConnection(2, UserRole.Staff, someoneElse));

        await registry.SendToUsersAsync([1], new RealtimeMessage(RealtimeTypes.CaseChanged, new { id = 7, status = CaseStatus.InProgress }), default);

        Assert.Equal("{\"type\":\"case.changed\",\"data\":{\"id\":7,\"status\":\"in_progress\"}}", Assert.Single(phone.Sent));
        Assert.Single(browser.Sent);
        Assert.Empty(someoneElse.Sent);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Registry_BrokenSocket_IsDropped()
    {
        var registry = new ConnectionRegistry(NullLogger<ConnectionRegistry>.Instance);
        var broken = new FakeSocket { FailOnSend = true };
        registry.Add(new RealtimeConnection(1, UserRole.Customer, broken));

        await registry.SendToUsersAsync([1], new RealtimeMessage(RealtimeTypes.Notification), default);

        Assert.Equal(0, registry.Count);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Registry_CloseUser_ClosesAllTheirSocketsAndNoOtherOne()
    {
        var registry = new ConnectionRegistry(NullLogger<ConnectionRegistry>.Instance);
        var a = new FakeSocket();
        var b = new FakeSocket();
        var other = new FakeSocket();
        registry.Add(new RealtimeConnection(1, UserRole.Technician, a));
        registry.Add(new RealtimeConnection(1, UserRole.Technician, b));
        registry.Add(new RealtimeConnection(2, UserRole.Technician, other));

        await registry.CloseUserAsync(1, default);

        Assert.Equal(0, registry.CountFor(1));
        Assert.Equal(1, registry.CountFor(2));
        Assert.Equal(WebSocketState.Closed, a.State);
        Assert.Equal(WebSocketState.Closed, b.State);
        Assert.Equal(WebSocketState.Open, other.State);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Registry_CloseASocketAlreadyClosed_DoesNotThrow()
    {
        var registry = new ConnectionRegistry(NullLogger<ConnectionRegistry>.Instance);
        var gone = new FakeSocket();
        var connection = new RealtimeConnection(1, UserRole.Customer, gone);
        registry.Add(connection);
        await gone.CloseAsync(WebSocketCloseStatus.NormalClosure, null, default);

        await registry.CloseAsync(connection, "token expired", default);
        await registry.CloseAsync(connection, "token expired", default);

        Assert.Equal(0, registry.Count);
    }

    /// <summary>An in-memory WebSocket that records what is sent to it.</summary>
    private sealed class FakeSocket : WebSocket
    {
        private WebSocketState _state = WebSocketState.Open;
        public List<string> Sent { get; } = [];
        public bool FailOnSend { get; init; }

        public override WebSocketCloseStatus? CloseStatus => null;
        public override string? CloseStatusDescription => null;
        public override WebSocketState State => _state;
        public override string? SubProtocol => null;

        public override void Abort() => _state = WebSocketState.Aborted;

        public override Task CloseAsync(WebSocketCloseStatus status, string? description, CancellationToken cancellationToken)
        {
            _state = WebSocketState.Closed;
            return Task.CompletedTask;
        }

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
            if (FailOnSend) throw new WebSocketException("connection reset");
            Sent.Add(Encoding.UTF8.GetString(buffer));
            return Task.CompletedTask;
        }
    }
}
