using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace PokerNight.Multiplayer;

public sealed record RuntimeConfiguration(Guid SessionId, string Role, Seat LocalSeat, Dictionary<Seat, bool> ControlledSeats);
public sealed record RuntimeAction(Guid SessionId, long HandId, long TurnId, long Sequence, Seat Seat, PokerAction Action, long Amount = 0)
{
    public PlayerAction ToPlayerAction() => new(SessionId, HandId, TurnId, Sequence, Action, Amount);
}
internal sealed record RuntimeActionResult(bool Accepted, Guid SessionId, long HandId, long TurnId, long Sequence,
    Seat Seat, PokerAction Action, bool Fatal = false);
public sealed record ClientView(PublicTableState Public, PrivateHand Private, Dictionary<Seat, string> Names);
public sealed record RuntimeStatus(bool Loaded, bool Installed, string? Lua, Guid SessionId, string? Role,
    bool ProgressIsolated = false, bool SnapshotError = false, bool Ended = false, string? Error = null, string? Stage = null);

// This directory is transient local IPC, not a diagnostic log. Never send host-frame.json to a peer.
public sealed class FileGameRuntime(string directory)
{
    private sealed record EndRequest(Guid SessionId);
    private sealed record Heartbeat(Guid SessionId, string ExpiresAt);
    private const int HeartbeatLifetimeSeconds = 15;
    private readonly object viewGate = new();
    private Guid resultSession;
    private long resultHand;
    private long dispatchSequence;
    public string DirectoryPath { get; } = Path.GetFullPath(directory);
    public RuntimeConfiguration? Configuration => Read<RuntimeConfiguration>("session-config.json");
    public RuntimeStatus? Status => Read<RuntimeStatus>("status.json");

    private T? Read<T>(string name) where T : class
    {
        try
        {
            using var input = new FileStream(Path.Combine(DirectoryPath, name), FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (input.Length is <= 0 or > WireCodec.MaximumFrameBytes) return null;
            return JsonSerializer.Deserialize<T>(input, WireCodec.Json);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private void Write<T>(string name, T value)
    {
        Directory.CreateDirectory(DirectoryPath);
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(value, WireCodec.Json);
        if (data.Length > WireCodec.MaximumFrameBytes) throw new InvalidDataException("IPC message too large.");
        string path = Path.Combine(DirectoryPath, name);
        // The game also knows the staging name of the file carrying its private cards.
        string temporary = name == "view.json" ? path + ".tmp" : path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, data);
            // The engine's Lua reader does not grant FILE_SHARE_DELETE on Windows.
            // Poll through short render-frame intervals before giving up on this IPC write.
            ReplaceWhenClosed(() => File.Move(temporary, path, overwrite: true), name);
        }
        finally { File.Delete(temporary); }
    }

    private static void ReplaceWhenClosed(Action operation, string name)
    {
        long started = Stopwatch.GetTimestamp();
        while (true)
        {
            try { operation(); return; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (Stopwatch.GetElapsedTime(started) >= TimeSpan.FromSeconds(1))
                    throw new IOException($"Não foi possível atualizar o IPC local ({name}).", e);
                Thread.Sleep(5);
            }
        }
    }

    public void Configure(RuntimeConfiguration configuration)
    {
        Directory.CreateDirectory(DirectoryPath);
        if (Configuration?.SessionId != configuration.SessionId)
        {
            ClearPrivateFrames();
            File.Delete(Path.Combine(DirectoryPath, "table-summary.json"));
            File.Delete(Path.Combine(DirectoryPath, "completed-hand.json"));
            WriteHeartbeat(configuration.SessionId, DateTimeOffset.UtcNow);
        }
        Write("session-config.json", configuration);
    }

    private static string HeartbeatTimestamp(DateTimeOffset time) => time.ToString("s", CultureInfo.InvariantCulture);

    private void WriteHeartbeat(Guid sessionId, DateTimeOffset now) =>
        Write("heartbeat.json", new Heartbeat(sessionId, HeartbeatTimestamp(now.AddSeconds(HeartbeatLifetimeSeconds))));

    internal async Task MaintainHeartbeat(Guid sessionId, CancellationTokenSource lifetime)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            while (await timer.WaitForNextTickAsync(lifetime.Token))
            {
                var now = DateTimeOffset.UtcNow;
                if (Configuration?.SessionId != sessionId || EndRequested(sessionId) ||
                    Read<Heartbeat>("heartbeat.json") is not { } beat || beat.SessionId != sessionId ||
                    string.CompareOrdinal(beat.ExpiresAt, HeartbeatTimestamp(now)) <= 0)
                    return;
                WriteHeartbeat(sessionId, now);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        finally { lifetime.Cancel(); }
    }
    public void Start(Guid sessionId) => Write("start.json", new { sessionId });
    public HostTableFrame? ReadHostFrame() => Read<HostTableFrame>("host-frame.json");
    public RuntimeAction? ReadLocalAction() => Read<RuntimeAction>("local-action.json");
    internal RuntimeActionResult? ReadActionResult() => Read<RuntimeActionResult>("action-result.json");
    public RuntimeAction SendAction(Seat seat, PlayerAction action)
    {
        var command = new RuntimeAction(action.SessionId, action.HandId, action.TurnId,
            Interlocked.Increment(ref dispatchSequence), seat, action.Action, action.Amount);
        Write("command.json", command);
        return command;
    }
    internal void CancelAction(RuntimeAction command) => Write("command-cancel.json", command);
    public bool Show(ClientView view)
    {
        lock (viewGate)
        {
            if (Configuration?.SessionId != view.Public.SessionId || EndRequested(view.Public.SessionId)) return false;
            Write("view.json", view);
            var table = view.Public;
            if (table.Street == "complete" && (resultSession != table.SessionId || table.HandId > resultHand) &&
                CompletedHandResult.FromTable(table) is { } result)
            {
                try { Write("completed-hand.json", result); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
                resultSession = table.SessionId;
                resultHand = table.HandId;
            }
            return true;
        }
    }
    public CompletedHandResult? ReadCompletedHand() =>
        Read<CompletedHandResult>("completed-hand.json") is { } result && result.IsValid() ? result : null;

    public void End(Guid sessionId)
    {
        if (Configuration?.SessionId == sessionId && !EndRequested(sessionId))
            Write("end.json", new { sessionId });
    }

    internal void Complete(Guid sessionId)
    {
        if (Configuration?.SessionId != sessionId) return;
        var table = Read<ClientView>("view.json")?.Public;
        if (table?.SessionId != sessionId) table = ReadHostFrame()?.Public;
        try
        {
            End(sessionId);
            if (table?.SessionId == sessionId)
            {
                Write("table-summary.json", new
                {
                    @public = new { table.HandId, table.TurnId, table.Sequence, table.Street, table.ActiveSeat }
                });
            }
        }
        finally { ClearPrivateFrames(); }
    }

    private void ClearPrivateFrames()
    {
        if (!Directory.Exists(DirectoryPath)) return;
        foreach (string name in new[] { "host-frame.json", "view.json", "command-cancel.json" })
        {
            foreach (string path in Directory.EnumerateFiles(DirectoryPath, name + ".*.tmp"))
                ReplaceWhenClosed(() => File.Delete(path), name);
            ReplaceWhenClosed(() => File.Delete(Path.Combine(DirectoryPath, name + ".tmp")), name);
            ReplaceWhenClosed(() => File.Delete(Path.Combine(DirectoryPath, name)), name);
        }
    }
    public bool EndRequested(Guid sessionId) => Read<EndRequest>("end.json")?.SessionId == sessionId;
    public void ActionError(Guid sessionId, long turnId) => Write("action-error.json", new { sessionId, turnId });
}
