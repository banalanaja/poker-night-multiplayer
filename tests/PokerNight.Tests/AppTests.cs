using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using PokerNight.App;
using PokerNight.Multiplayer;

static class AppTests
{
    public static Task RoomAddress()
    {
        var address = IPAddress.Parse("100.64.0.12");
        if (!RoomEndpoint.Parse(" 100.64.0.12 ", 27841).Equals(new IPEndPoint(address, 27841)) ||
            !RoomEndpoint.Parse("100.64.0.12:30001", 27841).Equals(new IPEndPoint(address, 30001)))
            throw new Exception("A valid IPv4 address or copied endpoint was changed.");

        foreach (string text in new[] { "", "127.0.0.1:80", "0.0.0.0", "224.1.2.3", "255.255.255.255", "[::1]:27841" })
        {
            try { RoomEndpoint.Parse(text, 27841); throw new Exception("Unexpected room endpoint accepted: " + text); }
            catch (ArgumentException) { }
        }
        return Task.CompletedTask;
    }

    public static Task InstallationValidation()
    {
        string root = Path.Combine(Path.GetTempPath(), "pnm-install-check-" + Guid.NewGuid().ToString("N"));
        string assets = Path.Combine(root, "assets");
        string game = Path.Combine(root, "game");
        string runtime = Path.Combine(root, "data");
        Directory.CreateDirectory(Path.Combine(assets, "profiles"));
        Directory.CreateDirectory(Path.Combine(game, "Archives"));
        try
        {
            byte[] executable = [1, 2, 3];
            string executableHash = Convert.ToHexString(SHA256.HashData(executable));
            File.WriteAllBytes(Path.Combine(game, "CelebrityPoker.exe"), executable);
            File.WriteAllText(Path.Combine(assets, "profiles", "steam-25257439.json"), JsonSerializer.Serialize(new GameBuildProfile(
                1, 3897800, "25257439", "test", "CelebrityPoker.exe", executableHash, "x64", "5.2", 8, 8, true), WireCodec.Json));
            var archive = Path.Combine(game, "Archives", "CP_pc_Project_PokerNightMultiplayer.ttarch2");
            var descriptor = Path.Combine(game, "Archives", "_resdesc_50_Project_PokerNightMultiplayer.lua");
            File.WriteAllBytes(archive, [4, 5, 6]); File.WriteAllBytes(descriptor, [7, 8, 9]);
            var install = new Installation(assets, runtime);
            string manifestDirectory = install.RuntimeDirectory(game); Directory.CreateDirectory(manifestDirectory);
            var files = new[] { new { name = Path.GetFileName(archive), sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(archive))) },
                new { name = Path.GetFileName(descriptor), sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(descriptor))) } };
            File.WriteAllText(Path.Combine(manifestDirectory, "install-manifest.json"), JsonSerializer.Serialize(new
            {
                schemaVersion = 1, modVersion = AppRelease.Version, gameDirectory = Path.GetFullPath(game),
                gameSha256 = executableHash, files
            }, WireCodec.Json));
            if (install.CheckInstallation(game).State != InstallationState.Installed) throw new Exception("Valid installation rejected");
            var manifestPath = Path.Combine(manifestDirectory, "install-manifest.json");
            var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
            manifest.Remove("modVersion"); File.WriteAllText(manifestPath, manifest.ToJsonString());
            if (install.CheckInstallation(game).State != InstallationState.WrongVersion) throw new Exception("Missing version was not reported");
            manifest["modVersion"] = AppRelease.Version; File.WriteAllText(manifestPath, manifest.ToJsonString());
            File.WriteAllBytes(archive, [10, 11, 12]);
            if (install.CheckInstallation(game).State != InstallationState.HashMismatch) throw new Exception("Changed mod file was not reported");
            return Task.CompletedTask;
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    public static Task LaunchSelection()
    {
        string selected = Path.Combine(Path.GetTempPath(), "pnm-launch-copy " + Guid.NewGuid().ToString("N"));
        string executable = Path.Combine(selected, "CelebrityPoker.exe");
        Directory.CreateDirectory(selected);
        try
        {
            byte[] supported = [1, 2, 3];
            File.WriteAllBytes(executable, supported);
            var profile = new GameBuildProfile(1, 3897800, "25257439", "test", "CelebrityPoker.exe",
                Convert.ToHexString(SHA256.HashData(supported)), "x64", "5.2", 8, 8, true);
            var fromSteam = GameLaunch.Prepare(profile, selected, selected + Path.DirectorySeparatorChar);
            if (!fromSteam.UseShellExecute || fromSteam.FileName != "steam://run/3897800")
                throw new Exception("The registered installation should open through Steam.");
            foreach (string? registration in new[] { Path.Combine(selected, "other library"), null })
            {
                var copy = GameLaunch.Prepare(profile, selected, registration);
                if (copy.UseShellExecute || copy.FileName != executable || copy.WorkingDirectory != selected ||
                    copy.Environment["SteamAppId"] != "3897800" || copy.Environment["SteamGameId"] != "3897800")
                    throw new Exception("The chosen copy should use its own executable and Steam app context.");
            }
            File.WriteAllBytes(executable, [7, 8, 9]);
            try { GameLaunch.Prepare(profile, selected, selected); throw new Exception("Unexpected executable accepted."); }
            catch (InvalidDataException) { }
            return Task.CompletedTask;
        }
        finally { File.Delete(executable); Directory.Delete(selected); }
    }

    public static Task Diagnostics()
    {
        string root = Path.Combine(Path.GetTempPath(), "pnm-diagnostics-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            const string secret = "PRIVATE_CARDS_DECK_SEED_NICKNAME_MUST_NOT_EXPORT";
            File.WriteAllText(Path.Combine(root, "view.json"), JsonSerializer.Serialize(new {
                @public = new { handId = 7, turnId = 11, sequence = 21, activeSeat = "heavy", street = "flop", communityCards = new[] { secret } },
                @private = new { cards = new[] { secret } }, names = secret, deck = secret, seed = secret }));
            File.WriteAllText(Path.Combine(root, "host-frame.json"), secret);
            File.WriteAllText(Path.Combine(root, "status.json"), JsonSerializer.Serialize(new {
                loaded = true, installed = true, sessionId = Guid.NewGuid(), role = "client",
                snapshotError = true, stage = "native_game_start", error = "native_game_start_failed", lua = secret }));
            File.WriteAllText(Path.Combine(root, "save.bundle"), secret); File.WriteAllText(Path.Combine(root, "game.log"), secret);
            File.WriteAllText(Path.Combine(root, "completed-hand.json"), JsonSerializer.Serialize(new
            {
                handId = 7, turnId = 11, communityCardCount = 3, pot = 0,
                seats = new[] { "max", "strongBad", "heavy", "tycho", "player" }.Select(seat =>
                    new { seat, chips = 10000, eliminated = false, recordedActions = 0 }),
                awards = new[] { new { amount = 200, winners = new[] { "heavy" }, privateCards = secret } },
                tournamentWinner = "heavy", privateCards = secret
            }));
            var journal = new DiagnosticJournal(root); journal.Add("session_failed", new IOException(secret));
            journal.Add("install_failed", new InstallationException(secret, "compile_lua", 1));
            // Reloading only restores structured, sanitized events.
            journal = new DiagnosticJournal(root);
            string zipPath = Path.Combine(root, "diagnostic.zip");
            DiagnosticBundle.Export(zipPath, new(AppRelease.Version, root, root, 27841, "lan", "client"), journal);
            using var zip = ZipFile.OpenRead(zipPath);
            if (!zip.Entries.Select(x => x.FullName).Order().SequenceEqual(new[] { "LEIA-ME.txt", "diagnostico.json", "eventos.json" }.Order())) throw new Exception("Unexpected diagnostic files.");
            foreach (var entry in zip.Entries)
            {
                using var reader = new StreamReader(entry.Open()); string text = reader.ReadToEnd();
                if (text.Contains(secret) || text.Contains(root)) throw new Exception("Private data leaked into diagnostic ZIP.");
            }
            using var report = JsonDocument.Parse(new StreamReader(zip.GetEntry("diagnostico.json")!.Open()).ReadToEnd());
            var runtime = report.RootElement.GetProperty("runtime");
            if (report.RootElement.GetProperty("completedHand").ValueKind != JsonValueKind.Null)
                throw new Exception("Unexpected fields in the retained result were exported.");
            if (report.RootElement.GetProperty("table").GetProperty("turnId").GetInt64() != 11 ||
                !runtime.GetProperty("SnapshotError").GetBoolean() ||
                runtime.GetProperty("stage").GetString() != "native_game_start" ||
                !runtime.GetProperty("gameStartFailed").GetBoolean()) throw new Exception("Missing useful diagnostic context.");
            File.Delete(Path.Combine(root, "view.json"));
            File.Delete(Path.Combine(root, "host-frame.json"));
            File.WriteAllText(Path.Combine(root, "table-summary.json"), JsonSerializer.Serialize(new
            {
                @public = new { handId = 7, turnId = 12, sequence = 22, activeSeat = "raise", street = "complete", cards = secret }
            }));
            string endedPath = Path.Combine(root, "ended-diagnostic.zip");
            DiagnosticBundle.Export(endedPath, new(AppRelease.Version, root, root, 27841, "lan", "client"), journal);
            using var endedZip = ZipFile.OpenRead(endedPath);
            using var readerAfterEnd = new StreamReader(endedZip.GetEntry("diagnostico.json")!.Open());
            var endedText = readerAfterEnd.ReadToEnd();
            using var endedReport = JsonDocument.Parse(endedText);
            var endedTable = endedReport.RootElement.GetProperty("table");
            if (endedText.Contains(secret) || endedTable.GetProperty("turnId").GetInt64() != 12 ||
                endedTable.GetProperty("street").GetString() != "complete" ||
                endedTable.GetProperty("activeSeat").ValueKind != JsonValueKind.Null)
                throw new Exception("End-of-session diagnostics failed to preserve a sanitized table summary.");
            return Task.CompletedTask;
        }
        finally { foreach (var file in Directory.EnumerateFiles(root)) File.Delete(file); Directory.Delete(root); }
    }
    public static Task PackageSafety()
    {
        string root = Path.Combine(Path.GetTempPath(), "pnm-package-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string archive = Path.Combine(root, "bad.zip");
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            using (var writer = new StreamWriter(zip.CreateEntry("../escape.txt").Open())) writer.Write("bad");
            try { Installation.ExtractSafe(archive, Path.Combine(root, "output")); throw new Exception("Zip traversal accepted."); }
            catch (InvalidDataException) { }
            if (File.Exists(Path.Combine(root, "escape.txt"))) throw new Exception("Zip escaped destination.");
            try { Installation.ExtractVerifiedTool(archive, Path.Combine(root, "output")); throw new Exception("Unverified tool accepted."); }
            catch (InvalidDataException) { }
            return Task.CompletedTask;
        }
        finally { foreach (var file in Directory.EnumerateFiles(root)) File.Delete(file); Directory.Delete(root); }
    }
}
