using System.Net;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using PokerNight.App;
using PokerNight.Multiplayer;

static class LiveBridgeTests
{
    public static async Task Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "pnm-bridge-" + Guid.NewGuid().ToString("N"));
        string hostPath = Path.Combine(root, "host"), guestPath = Path.Combine(root, "guest");
        Directory.CreateDirectory(hostPath); Directory.CreateDirectory(guestPath);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var host = new FileGameRuntime(hostPath); var guest = new FileGameRuntime(guestPath);
        const string hash = "7D6E8BD48AC434EF59EAEDD61A3704D5DF7934A5593A204F247E93A0194FFBC9";
        await using var server = new GameTransport(IPAddress.Loopback, 0, hash, "Host", Seat.Player, host, expectedHumans: 2);
        Task serverRun = server.RunAsync(timeout.Token);
        Task guestRun = new GameClient(guest).RunAsync(server.Endpoint.Address, server.Endpoint.Port,
            new(WireCodec.Version, hash, "Guest"), Seat.Heavy, timeout.Token);
        async Task Wait(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string? stage = null)
        {
            try
            {
                while (!condition()) await Task.Delay(30, timeout.Token);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                throw new TimeoutException($"Bridge did not reach {stage}.");
            }
        }
        string ReadText(string name)
        {
            using var file = new FileStream(name, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(file);
            return reader.ReadToEnd();
        }
        T Read<T>(string name) => JsonSerializer.Deserialize<T>(ReadText(name), WireCodec.Json)!;
        void Write<T>(string name, T value)
        {
            string temporary = name + ".tmp";
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(value, WireCodec.Json));
            File.Move(temporary, name, true);
        }
        void WriteResult(RuntimeAction action, bool accepted, bool fatal = false) =>
            Write(Path.Combine(hostPath, "action-result.json"), new
            {
                accepted, fatal, action.SessionId, action.HandId, action.TurnId, action.Sequence, action.Seat, action.Action
            });
        bool engineFailureObserved = false;
        try
        {
            await Wait(() => server.Snapshot.Started);
            var session = server.Snapshot.SessionId;
            string hostHeartbeat = Path.Combine(hostPath, "heartbeat.json"), guestHeartbeat = Path.Combine(guestPath, "heartbeat.json");
            DateTime Expiration(string path)
            {
                var heartbeat = Read<JsonElement>(path);
                if (heartbeat.GetProperty("sessionId").GetGuid() != session)
                    throw new Exception("Heartbeat does not belong to the live session.");
                return DateTime.ParseExact(heartbeat.GetProperty("expiresAt").GetString()!, "s", CultureInfo.InvariantCulture);
            }
            await Wait(() => File.Exists(hostHeartbeat) && File.Exists(guestHeartbeat));
            var hostExpiration = Expiration(hostHeartbeat);
            var guestExpiration = Expiration(guestHeartbeat);
            await Wait(() => Expiration(hostHeartbeat) > hostExpiration && Expiration(guestHeartbeat) > guestExpiration);
            var players = Enum.GetValues<Seat>().Select(seat => new PublicPlayerState(seat, 1000, 0, false, false, false)).ToArray();
            var table = new PublicTableState(session, 1, 1, 1, Seat.Heavy, "preflop", 150, 100, 200, [], players, new());
            var hands = new Dictionary<Seat, Card[]> {
                [Seat.Heavy] = [new(14,1),new(14,2)], [Seat.Max] = [new(2,3),new(3,4)],
                [Seat.Player] = [new(4,1),new(5,2)], [Seat.Tycho] = [], [Seat.StrongBad] = [] };
            Write(Path.Combine(hostPath, "host-frame.json"), new HostTableFrame(table, hands));
            string viewFile = Path.Combine(guestPath, "view.json");
            await Wait(() => File.Exists(viewFile));
            var view = Read<ClientView>(viewFile);
            if (view.Private.Seat != Seat.Heavy || !view.Private.Cards.SequenceEqual(hands[Seat.Heavy])) throw new Exception("Guest hand mismatch.");
            if (ReadText(viewFile).Contains("holeCards", StringComparison.Ordinal)) throw new Exception("Host-only data leaked.");
            if (view.Private.Cards.Intersect(hands[Seat.Max]).Any()) throw new Exception("Opponent cards leaked.");
            if (OperatingSystem.IsWindows())
            {
                // Match Lua's reader: allow reads/writes, but not replacing the open file.
                string lockPath = Path.Combine(root, "lua-reader");
                var lockedRuntime = new FileGameRuntime(lockPath);
                lockedRuntime.Configure(new(session, "client", Seat.Heavy, new() { [Seat.Heavy] = true }));
                lockedRuntime.Show(view);
                using var reader = new FileStream(Path.Combine(lockPath, "view.json"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                Task replace = Task.Run(() => lockedRuntime.Show(view));
                await Task.Delay(200, timeout.Token);
                if (replace.IsCompleted) throw new Exception("IPC replacement did not wait for the Lua reader.");
                reader.Dispose();
                await replace;
            }
            Write(Path.Combine(guestPath, "local-action.json"), new RuntimeAction(session, 1, 1, 1, Seat.Heavy, PokerAction.Call));
            string command = Path.Combine(hostPath, "command.json");
            await Wait(() => File.Exists(command));
            var action = Read<RuntimeAction>(command);
            if (action.Seat != Seat.Heavy || action.Action != PokerAction.Call || action.TurnId != 1) throw new Exception("Action lost binding.");
            File.Delete(command);
            // A second sequence cannot consume the same authoritative turn.
            string rejection = Path.Combine(guestPath, "action-error.json");
            Write(Path.Combine(guestPath, "local-action.json"), new RuntimeAction(session, 1, 1, 2, Seat.Heavy, PokerAction.Raise, 400));
            await Wait(() => File.Exists(rejection) && Read<JsonElement>(rejection).GetProperty("turnId").GetInt64() == 1);
            if (File.Exists(command)) throw new Exception("Turn consumed twice.");
            Write(Path.Combine(guestPath, "local-action.json"), new RuntimeAction(session, 1, 999, 3, Seat.Heavy, PokerAction.Call));
            await Wait(() => File.Exists(rejection) && Read<JsonElement>(rejection).GetProperty("turnId").GetInt64() == 999);
            if (File.Exists(command)) throw new Exception("Stale turn dispatched to engine.");
            WriteResult(action with { Sequence = action.Sequence + 1 }, accepted: false);
            await Task.Delay(250, timeout.Token);
            if (Read<JsonElement>(rejection).GetProperty("turnId").GetInt64() == 1) throw new Exception("Wrong engine result reopened the turn.");
            WriteResult(action, accepted: false);
            await Wait(() => Read<JsonElement>(rejection).GetProperty("turnId").GetInt64() == 1);
            Write(Path.Combine(guestPath, "local-action.json"), new RuntimeAction(session, 1, 1, 4, Seat.Heavy, PokerAction.Raise, 400));
            await Wait(() => File.Exists(command));
            var retry = Read<RuntimeAction>(command);
            if (retry.Sequence <= action.Sequence || retry.Action != PokerAction.Raise) throw new Exception("Engine rejection lost the retry.");
            File.Delete(command);
            WriteResult(retry, accepted: true);
            File.Delete(rejection);
            Write(Path.Combine(guestPath, "local-action.json"), new RuntimeAction(session, 1, 1, 5, Seat.Heavy, PokerAction.Call));
            await Wait(() => File.Exists(rejection) && Read<JsonElement>(rejection).GetProperty("turnId").GetInt64() == 1);
            if (File.Exists(command)) throw new Exception("Accepted engine result reopened the turn.");
            var second = table with
            {
                TurnId = 3,
                Sequence = 2,
                Street = "complete",
                ActiveSeat = null,
                RecentActions =
                [
                    new(Seat.Heavy, TableActionKind.Bet, 400, 1, Raised: true),
                    new(Seat.Max, TableActionKind.AllIn, 100, 2)
                ],
                Pot = 0,
                Players = players.Select(player => player with
                {
                    Chips = player.Seat == Seat.Heavy ? 5000 : 0,
                    Eliminated = player.Seat != Seat.Heavy
                }).ToArray(),
                PotAwards = [new(200, [Seat.Max, Seat.Heavy]), new(100, [Seat.Heavy])],
                TournamentWinner = Seat.Heavy
            };
            Write(Path.Combine(hostPath, "host-frame.json"), new HostTableFrame(second, hands));
            await Wait(() => Read<ClientView>(viewFile).Public.Sequence == 2);
            var settled = Read<ClientView>(viewFile);
            if (settled.Public.RecentActions is not { Length: 2 } history ||
                history[0].Action != TableActionKind.Bet || !history[0].Raised || history[1].Raised ||
                settled.Public.PotAwards is not { Length: 2 } awards ||
                !awards[0].Winners.SequenceEqual([Seat.Max, Seat.Heavy]) ||
                !awards[1].Winners.SequenceEqual([Seat.Heavy]) || settled.Public.RevealedHands.Count != 0 ||
                settled.Public.TournamentWinner != Seat.Heavy)
                throw new Exception("Ordered actions or public pot results were lost.");
            try
            {
                PrivacyProjection.ForSeat(new(second with { RecentActions = [history[1], history[0]] }, hands), Seat.Heavy);
                throw new Exception("Out-of-order animation events were permitted.");
            }
            catch (InvalidDataException) { }
            try
            {
                PrivacyProjection.ForSeat(new(second with { TournamentWinner = Seat.Max }, hands), Seat.Heavy);
                throw new Exception("An eliminated player was accepted as the tournament winner.");
            }
            catch (InvalidDataException) { }
            Write(Path.Combine(hostPath, "host-frame.json"), new HostTableFrame(table with { HandId = 2, TurnId = 4, Sequence = 3, ActiveSeat = Seat.Player }, hands));
            await Wait(() => Read<ClientView>(viewFile).Public.TurnId == 4);
            Write(Path.Combine(hostPath, "local-action.json"), new RuntimeAction(session, 2, 4, 1, Seat.Player, PokerAction.Call));
            await Wait(() => File.Exists(command));
            WriteResult(Read<RuntimeAction>(command), accepted: false, fatal: true);
            try { await serverRun.WaitAsync(timeout.Token); }
            catch (InvalidDataException) { engineFailureObserved = true; }
            if (!engineFailureObserved || !host.EndRequested(session)) throw new Exception("Engine failure left the room open.");
            try { await guestRun.WaitAsync(timeout.Token); }
            catch (OperationCanceledException) when (!timeout.IsCancellationRequested) { }
            if (File.Exists(Path.Combine(hostPath, "host-frame.json")) || File.Exists(Path.Combine(hostPath, "view.json")) ||
                File.Exists(viewFile)) throw new Exception("Private card frames remained after transport shutdown.");
            string? previousResult = null;
            foreach (string directory in new[] { hostPath, guestPath })
            {
                var summary = Read<JsonElement>(Path.Combine(directory, "table-summary.json")).GetProperty("public");
                if (summary.GetProperty("turnId").GetInt64() != 4 || summary.EnumerateObject().Count() != 5)
                    throw new Exception("Session cleanup retained private data or lost table progress.");
                string zipPath = Path.Combine(directory, "diagnostic.zip");
                DiagnosticBundle.Export(zipPath, new(AppRelease.Version, directory, directory, 27841, "loopback",
                    directory == hostPath ? "host" : "client"), new DiagnosticJournal());
                using var zip = ZipFile.OpenRead(zipPath);
                using var report = JsonDocument.Parse(zip.GetEntry("diagnostico.json")!.Open());
                var result = report.RootElement.GetProperty("completedHand");
                var resultText = result.GetRawText();
                if (previousResult is not null && resultText != previousResult)
                    throw new Exception("Host and guest exported different results for the same hand.");
                previousResult = resultText;
                var names = result.EnumerateObject().Select(property => property.Name).ToHashSet();
                if (!names.SetEquals(["handId", "turnId", "communityCardCount", "pot", "seats", "awards", "tournamentWinner"]) ||
                    result.GetProperty("handId").GetInt64() != 1 || result.GetProperty("turnId").GetInt64() != 3 ||
                    result.GetProperty("tournamentWinner").GetString() != "heavy" ||
                    result.GetProperty("awards").GetArrayLength() != 2 ||
                    result.GetProperty("seats").EnumerateArray().Single(seat =>
                        seat.GetProperty("seat").GetString() == "heavy").GetProperty("recordedActions").GetInt32() != 1)
                    throw new Exception("Final result was lost or included fields outside the diagnostic allowlist.");
            }
            guest.Configure(new(Guid.NewGuid(), "client", Seat.Heavy, new() { [Seat.Heavy] = true }));
            if (guest.ReadCompletedHand() is not null) throw new Exception("The previous session result survived opening a new room.");
        }
        finally
        {
            timeout.Cancel();
            try { await guestRun; } catch (OperationCanceledException) { }
            try { await serverRun; } catch (InvalidDataException) when (engineFailureObserved) { }
            // Fixed task-owned files only; do not recursively remove a computed directory.
            foreach (string directory in Directory.EnumerateDirectories(root))
            {
                foreach (string file in Directory.EnumerateFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
            Directory.Delete(root);
        }
    }
}
