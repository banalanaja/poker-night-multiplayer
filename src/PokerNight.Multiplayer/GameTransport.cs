using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace PokerNight.Multiplayer;

// A session transports the live engine state. Poker rules and bot decisions remain in the host game.
public sealed class GameTransport : IAsyncDisposable
{
    private sealed record PendingAction(Guid Connection, RuntimeAction Command);

    private sealed class Peer(TcpClient socket)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public TcpClient Socket { get; } = socket;
        public bool Joined { get; set; }
        private readonly SemaphoreSlim send = new(1);
        public async Task Send(WireMessage value, CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            bool acquired = false;
            try
            {
                await send.WaitAsync(timeout.Token); acquired = true;
                await WireCodec.WriteAsync(Socket.GetStream(), value, timeout.Token);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new IOException("Peer send timeout."); }
            finally { if (acquired) send.Release(); }
        }
    }
    private readonly TcpListener listener;
    private readonly FileGameRuntime runtime;
    private readonly Lobby lobby;
    private readonly ActionAuthority authority = new();
    private readonly Dictionary<Guid, Peer> peers = new();
    private readonly object gate = new();
    private readonly SemaphoreSlim lobbySend = new(1);
    private readonly CancellationTokenSource lifetime = new();
    private readonly List<Task> clients = new();
    private HostTableFrame? current;
    private PendingAction? pendingAction;
    private long lastFrame = -1;
    private long hostActionSequence;
    private long disconnectedSequence;
    private long pendingSince;
    private static readonly TimeSpan ActionTimeout = TimeSpan.FromSeconds(10);
    private bool started;
    private long lastHand;
    private readonly HashSet<Seat> disconnected = new();
    private readonly int expectedHumans;
    public IPEndPoint Endpoint => (IPEndPoint)listener.LocalEndpoint;
    public LobbyState Snapshot => lobby.Snapshot();

    public GameTransport(IPAddress address, int port, string gameSha256, string hostName, Seat hostSeat,
        FileGameRuntime runtime, Guid? sessionId = null, int expectedHumans = 0)
    {
        if (expectedHumans != 0 && expectedHumans is < 2 or > 5) throw new ArgumentOutOfRangeException(nameof(expectedHumans));
        this.expectedHumans = expectedHumans;
        this.runtime = runtime;
        Guid host = Guid.NewGuid();
        lobby = new(gameSha256, host, sessionId);
        lobby.Join(host, new(WireCodec.Version, gameSha256, hostName));
        lobby.SelectSeat(host, hostSeat); lobby.SetReady(host, true);
        listener = new(address, port); listener.Start();
        try { runtime.Configure(new(lobby.SessionId, "host", hostSeat, new() { [hostSeat] = true })); }
        catch { listener.Stop(); throw; }
    }

    public bool TryStart()
    {
        lock (gate)
        {
            if (started || !lobby.CanStart(Math.Max(2, expectedHumans))) return false;
            var snapshot = lobby.Snapshot();
            var people = snapshot.Seats.Where(x => !x.IsBot).ToArray();
            var hostSeat = lobby.FindSeat(lobby.HostConnectionId)!.Value;
            runtime.Configure(new(lobby.SessionId, "host", hostSeat, people.ToDictionary(x => x.Seat, _ => true)));
            runtime.Start(lobby.SessionId);
            lobby.Start(lobby.HostConnectionId);
            started = true;
            return true;
        }
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.Token);
        Task heartbeat = runtime.MaintainHeartbeat(lobby.SessionId, linked);
        Task pump = Pump(linked.Token);
        Task stopOnPump = pump.ContinueWith(_ => linked.Cancel(), CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        try
        {
            while (!linked.IsCancellationRequested)
            {
                var socket = await listener.AcceptTcpClientAsync(linked.Token);
                lock (gate)
                {
                    if (peers.Count >= 4) { socket.Dispose(); continue; }
                    var peer = new Peer(socket); peers.Add(peer.Id, peer);
                    clients.RemoveAll(x => x.IsCompleted); clients.Add(Serve(peer, linked.Token));
                }
            }
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested) { }
        finally
        {
            linked.Cancel(); listener.Stop();
            lock (gate) foreach (var peer in peers.Values) peer.Socket.Dispose();
            try { await Task.WhenAll(clients.Append(pump).Append(stopOnPump).Append(heartbeat)); }
            finally { runtime.Complete(lobby.SessionId); }
        }
    }

    private async Task Serve(Peer peer, CancellationToken token)
    {
        try
        {
            peer.Socket.NoDelay = true;
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(10));
            var hello = await WireCodec.ReadAsync(peer.Socket.GetStream(), deadline.Token);
            if (hello?.Type != "hello") return;
            lock (gate) lobby.Join(peer.Id, hello.Read<Hello>());
            await peer.Send(WireMessage.From("welcome", new Welcome(lobby.SessionId, peer.Id)), token);
            lock (gate) peer.Joined = true;
            await BroadcastLobby(token);
            while (await WireCodec.ReadAsync(peer.Socket.GetStream(), token) is { } message)
            {
                long? requestedTurn = null;
                try
                {
                    switch (message.Type)
                    {
                        case "selectSeat":
                            lock (gate) lobby.SelectSeat(peer.Id, message.Read<SeatRequest>().Seat);
                            break;
                        case "ready":
                            lock (gate) lobby.SetReady(peer.Id, message.Read<ReadyRequest>().Ready);
                            break;
                        case "action":
                            if (lobby.FindSeat(peer.Id) is not { } seat) throw new InvalidOperationException();
                            var action = message.Read<PlayerAction>(); requestedTurn = action.TurnId;
                            Accept(peer.Id, seat, action);
                            continue;
                        default: throw new InvalidOperationException();
                    }
                    if (expectedHumans > 0) TryStart();
                    await BroadcastLobby(token);
                }
                catch (InvalidOperationException)
                {
                    await peer.Send(WireMessage.From("error", new ProtocolError(message.Type == "selectSeat" ? "seat_unavailable" : "invalid_request", "Pedido inválido para o estado atual.", requestedTurn)), token);
                }
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or SocketException or JsonException or OperationCanceledException or ObjectDisposedException) { }
        finally
        {
            lock (gate)
            {
                if (started && lobby.FindSeat(peer.Id) is { } seat) disconnected.Add(seat);
                lobby.Disconnect(peer.Id);
                peers.Remove(peer.Id);
            }
            peer.Socket.Dispose();
            try { await BroadcastLobby(token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }
    }

    private void Accept(Guid connection, Seat seat, PlayerAction action)
    {
        lock (gate)
        {
            if (!started || current is null || !TryDispatch(connection, seat, action, current.Public))
                throw new InvalidOperationException("Ação recusada.");
        }
    }

    // All callers hold gate. Keep the turn reserved until the Lua engine confirms or rejects the command.
    private bool TryDispatch(Guid connection, Seat seat, PlayerAction action, PublicTableState table)
    {
        if (pendingAction is not null || !authority.TryAccept(connection, seat, action, table, out _)) return false;
        try
        {
            pendingAction = new(connection, runtime.SendAction(seat, action));
            pendingSince = Stopwatch.GetTimestamp();
        }
        catch
        {
            authority.ReleaseRejectedTurn(action.SessionId, action.HandId, action.TurnId);
            throw;
        }
        return true;
    }

    // Called under gate with the same table that will be used to validate new requests.
    private PendingAction? ReconcileEngineAction(PublicTableState table)
    {
        if (pendingAction is not { } pending) return null;
        var command = pending.Command;
        if (Stopwatch.GetElapsedTime(pendingSince) >= ActionTimeout)
        {
            try { runtime.CancelAction(command); }
            catch (IOException)
            {
                pendingSince = Stopwatch.GetTimestamp();
                return null;
            }
            pendingAction = null;
            pendingSince = 0;
            authority.ReleaseRejectedTurn(command.SessionId, command.HandId, command.TurnId);
            return pending;
        }
        var result = runtime.ReadActionResult();
        if (result is not null && result.SessionId == command.SessionId && result.HandId == command.HandId &&
            result.TurnId == command.TurnId && result.Sequence == command.Sequence &&
            result.Seat == command.Seat && result.Action == command.Action)
        {
            pendingAction = null;
            pendingSince = 0;
            if (result.Accepted) return null;
            if (result.Fatal || pending.Connection == Guid.Empty)
                throw new InvalidDataException("O motor do jogo não conseguiu aplicar a ação. A sessão foi encerrada.");
            authority.ReleaseRejectedTurn(command.SessionId, command.HandId, command.TurnId);
            return pending;
        }
        // The engine can advance before the next IPC poll.
        if (table.HandId != command.HandId || table.TurnId != command.TurnId)
        {
            pendingAction = null;
            pendingSince = 0;
        }
        return null;
    }

    private async Task NotifyEngineRejection(PendingAction rejected, CancellationToken token)
    {
        long turnId = rejected.Command.TurnId;
        if (rejected.Connection == lobby.HostConnectionId)
        {
            runtime.ActionError(lobby.SessionId, turnId);
            return;
        }
        Peer? peer;
        lock (gate) peers.TryGetValue(rejected.Connection, out peer);
        if (peer is not null)
            await SendToPeer(peer, WireMessage.From("error", new ProtocolError("engine_rejected", "A ação foi recusada pelo jogo.", turnId)), token);
    }

    private async Task Pump(CancellationToken token)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
            while (await timer.WaitForNextTickAsync(token))
            {
                if (runtime.EndRequested(lobby.SessionId)) { lifetime.Cancel(); return; }
                var frame = runtime.ReadHostFrame();
                if (frame is null || frame.Public.SessionId != lobby.SessionId) continue;
                bool lobbyChanged = false;
                PendingAction? rejected;
                lock (gate)
                {
                    if (!started || (current is not null && frame.Public.Sequence < current.Public.Sequence)) continue;
                    current = frame;
                    rejected = ReconcileEngineAction(frame.Public);
                    if (frame.Public.HandId != lastHand)
                    {
                        lobby.HandFinished();
                        if (disconnected.Count > 0)
                        {
                            lobbyChanged = true;
                            var seats = lobby.Snapshot().Seats.Where(x => !x.IsBot).ToDictionary(x => x.Seat, _ => true);
                            runtime.Configure(new(lobby.SessionId, "host", lobby.FindSeat(lobby.HostConnectionId)!.Value, seats));
                            disconnected.Clear();
                        }
                        lastHand = frame.Public.HandId;
                    }
                }
                if (rejected is not null) await NotifyEngineRejection(rejected, token);
                if (lobbyChanged) await BroadcastLobby(token);
                if (frame.Public.ActiveSeat is { } active)
                {
                    lock (gate)
                    {
                        if (disconnected.Contains(active))
                        {
                            var action = new PlayerAction(lobby.SessionId, frame.Public.HandId, frame.Public.TurnId,
                                ++disconnectedSequence, ActionAuthority.DisconnectedAction(frame.Public.ToCall));
                            TryDispatch(Guid.Empty, active, action, frame.Public);
                        }
                    }
                }
                if (runtime.ReadLocalAction() is { } local && local.SessionId == lobby.SessionId && local.Sequence > hostActionSequence)
                {
                    hostActionSequence = local.Sequence;
                    if (lobby.FindSeat(lobby.HostConnectionId) == local.Seat)
                    {
                        try { Accept(lobby.HostConnectionId, local.Seat, local.ToPlayerAction()); }
                        catch (InvalidOperationException) { runtime.ActionError(lobby.SessionId, local.TurnId); }
                    }
                }
                if (frame.Public.Sequence <= lastFrame) continue;
                var names = lobby.Snapshot().Seats.ToDictionary(x => x.Seat, x => x.IsBot ? "Bot" : x.Nickname);
                bool hostViewReady = true;
                if (lobby.FindSeat(lobby.HostConnectionId) is { } hostSeat)
                {
                    var own = PrivacyProjection.ForSeat(frame, hostSeat);
                    try { hostViewReady = runtime.Show(new(own.Public, own.Private, names)); }
                    catch (IOException) { hostViewReady = false; }
                }
                if (hostViewReady) lastFrame = frame.Public.Sequence;
                foreach (var peer in JoinedPeers())
                {
                    if (lobby.FindSeat(peer.Id) is not { } seat) continue;
                    var view = PrivacyProjection.ForSeat(frame, seat);
                    await SendToPeer(peer, WireMessage.From("publicTable", view.Public), token);
                    await SendToPeer(peer, WireMessage.From("privateHand", view.Private), token);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private Peer[] JoinedPeers() { lock (gate) return [.. peers.Values.Where(x => x.Joined)]; }
    private async Task BroadcastLobby(CancellationToken token)
    {
        await lobbySend.WaitAsync(token);
        try
        {
            var message = WireMessage.From("lobby", lobby.Snapshot());
            await Task.WhenAll(JoinedPeers().Select(peer => SendToPeer(peer, message, token)));
        }
        finally { lobbySend.Release(); }
    }

    private static async Task SendToPeer(Peer peer, WireMessage message, CancellationToken token)
    {
        try { await peer.Send(message, token); }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException) { peer.Socket.Dispose(); }
    }
    public ValueTask DisposeAsync() { lifetime.Cancel(); listener.Stop(); return ValueTask.CompletedTask; }
}
