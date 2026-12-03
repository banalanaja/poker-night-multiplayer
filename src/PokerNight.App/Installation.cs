using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using PokerNight.Multiplayer;

namespace PokerNight.App;

public static class AppRelease
{
    public const string Version = BuildIdentity.ModVersion;
}

public sealed class InstallationException(string message, string step, int exitCode) : IOException(message)
{
    public string Step { get; } = step;
    public int ExitCode { get; } = exitCode;
}

public enum InstallationState
{
    Installed,
    InvalidGame,
    MissingManifest,
    InvalidManifest,
    WrongVersion,
    WrongGamePath,
    WrongGameHash,
    MissingFile,
    HashMismatch
}

public sealed record InstallationCheck(InstallationState State, string Message)
{
    public bool IsInstalled => State == InstallationState.Installed;
}

public sealed class Installation(string assets, string dataDirectory)
{
    private static readonly string[] ModFiles = ["CP_pc_Project_PokerNightMultiplayer.ttarch2", "_resdesc_50_Project_PokerNightMultiplayer.lua"];
    public const string ToolUrl = "https://github.com/HeitorSpectre/TTG-Tools/releases/download/v.1.16.1/TTG.Tools.1.16.1.zip";
    public const string ToolHash = "535E26200666CD584E33C2E262CCA478183C578439EDA3E0AB39A4D8281F4614";
    public string DataDirectory { get; } = Path.GetFullPath(dataDirectory);
    public GameBuildProfile Profile => GameBuildProfile.Load(Path.Combine(assets, "profiles", "steam-25257439.json"));
    public string RuntimeDirectory(string game)
    {
        string key = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.TrimEndingDirectorySeparator(Path.GetFullPath(game)).ToUpperInvariant())))[..12];
        return Path.Combine(DataDirectory, "runtime-" + key);
    }
    public InstallationCheck CheckInstallation(string game)
    {
        try
        {
            Profile.Verify(game);
            string manifestPath = Path.Combine(RuntimeDirectory(game), "install-manifest.json");
            if (!File.Exists(manifestPath)) return new(InstallationState.MissingManifest, "O manifesto desta instalação não foi encontrado. Clique em Instalar / atualizar mod.");
            using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
            if (manifest.RootElement.GetProperty("schemaVersion").GetInt32() != 1) return new(InstallationState.InvalidManifest, "O manifesto da instalação não é compatível com esta versão.");
            if (!manifest.RootElement.TryGetProperty("modVersion", out var version) || version.GetString() != AppRelease.Version) return new(InstallationState.WrongVersion, "O mod está desatualizado. Clique em Instalar / atualizar mod.");
            string selectedGame = Path.TrimEndingDirectorySeparator(Path.GetFullPath(game));
            if (!string.Equals(manifest.RootElement.GetProperty("gameDirectory").GetString(), selectedGame, StringComparison.OrdinalIgnoreCase)) return new(InstallationState.WrongGamePath, "O manifesto pertence a outra pasta do jogo. Escolha a pasta correta e atualize o mod.");
            if (!string.Equals(manifest.RootElement.GetProperty("gameSha256").GetString(), Profile.Sha256, StringComparison.OrdinalIgnoreCase)) return new(InstallationState.WrongGameHash, "O manifesto foi criado para outra build do jogo. Verifique a instalação Steam.");
            string[] expected = ModFiles;
            var files = manifest.RootElement.GetProperty("files").EnumerateArray().ToArray();
            if (files.Length != expected.Length || expected.Any(name => files.Count(x => x.GetProperty("name").GetString() == name) != 1)) return new(InstallationState.InvalidManifest, "O manifesto não descreve exatamente os arquivos do mod.");
            foreach (string name in expected)
            {
                string path = Path.Combine(game, "Archives", name);
                if (!File.Exists(path)) return new(InstallationState.MissingFile, $"O arquivo do mod não foi encontrado: {name}.");
                var entry = files.Single(x => x.GetProperty("name").GetString() == name);
                if (!string.Equals(Hash(path), entry.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase)) return new(InstallationState.HashMismatch, $"O arquivo do mod foi alterado: {name}. Reinstale somente depois de resolver a instalação anterior.");
            }
            return new(InstallationState.Installed, "Mod instalado. Escolha Criar sala ou Entrar na sala.");
        }
        catch (InvalidDataException) { return new(InstallationState.InvalidGame, "A build do jogo não é compatível com esta versão do mod."); }
        catch (FileNotFoundException) { return new(InstallationState.MissingFile, "Um arquivo necessário da instalação não foi encontrado."); }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException) { return new(InstallationState.InvalidManifest, "Não foi possível validar o manifesto da instalação."); }
    }
    public bool IsInstalled(string game) => CheckInstallation(game).IsInstalled;
    private static string Hash(string path) { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)); }

    private void QuarantinePreviousVersion(string game, string manifestPath)
    {
        try
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
            string selectedGame = Path.TrimEndingDirectorySeparator(Path.GetFullPath(game));
            if (!manifest.RootElement.TryGetProperty("gameDirectory", out var directory) ||
                !string.Equals(directory.GetString(), selectedGame, StringComparison.OrdinalIgnoreCase) ||
                manifest.RootElement.TryGetProperty("modVersion", out var version) && version.GetString() == AppRelease.Version)
                return;
            var files = manifest.RootElement.TryGetProperty("files", out var entries) && entries.ValueKind == JsonValueKind.Array
                ? entries.EnumerateArray().ToArray() : [];
            if (files.Length != ModFiles.Length || ModFiles.Any(name => files.Count(x => x.TryGetProperty("name", out var value) && value.GetString() == name) != 1))
                return;
            string recovery = Path.Combine(RuntimeDirectory(game), "recovery-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(recovery);
            foreach (string name in ModFiles)
            {
                string target = Path.Combine(game, "Archives", name);
                if (File.Exists(target)) File.Move(target, Path.Combine(recovery, name));
            }
            File.Move(manifestPath, Path.Combine(recovery, "install-manifest.json"));
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            throw new IOException("Não foi possível guardar a instalação anterior para atualização segura.", e);
        }
    }

    public static void ExtractVerifiedTool(string archive, string destination)
    {
        if (Hash(archive) != ToolHash) throw new InvalidDataException("A ferramenta baixada não passou na verificação de integridade.");
        ExtractSafe(archive, destination);
    }
    public static void ExtractSafe(string archive, string destination)
    {
        string root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(archive);
        long total = 0;
        foreach (var entry in zip.Entries)
        {
            string path = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || Path.IsPathRooted(entry.FullName) ||
                entry.FullName.Contains(':') || ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                throw new InvalidDataException("Caminho inválido no pacote.");
            total = checked(total + entry.Length);
            if (total > 512 * 1024 * 1024 || zip.Entries.Count > 5000) throw new InvalidDataException("Pacote grande demais.");
        }
        Directory.CreateDirectory(root); zip.ExtractToDirectory(root, overwriteFiles: true);
    }
    private async Task<string> Tools(IProgress<string> progress, CancellationToken token)
    {
        string? local = Environment.GetEnvironmentVariable("PNM_TTG_DIRECTORY");
        if (!string.IsNullOrEmpty(local)) return Path.GetFullPath(local); // Local developer test; not part of the user setup.
        string archive = Path.Combine(DataDirectory, "ttg-1.16.1.zip");
        Directory.CreateDirectory(DataDirectory);
        if (!File.Exists(archive) || Hash(archive) != ToolHash)
        {
            progress.Report("Baixando a ferramenta de instalação verificada…");
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            using var response = await http.GetAsync(ToolUrl, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > 128 * 1024 * 1024) throw new InvalidDataException("Download grande demais.");
            string temporary = archive + ".download";
            try
            {
                await using (var output = File.Create(temporary))
                await using (var input = await response.Content.ReadAsStreamAsync(token))
                {
                    byte[] buffer = new byte[65536]; long bytes = 0; int count;
                    while ((count = await input.ReadAsync(buffer, token)) > 0)
                    { bytes += count; if (bytes > 128 * 1024 * 1024) throw new InvalidDataException("Download grande demais."); await output.WriteAsync(buffer.AsMemory(0, count), token); }
                }
                if (Hash(temporary) != ToolHash) throw new InvalidDataException("A ferramenta baixada não passou na verificação de integridade.");
                File.Move(temporary, archive, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        progress.Report("Conferindo e preparando a ferramenta de instalação…");
        string tools = Path.Combine(DataDirectory, "tools", "ttg-1.16.1");
        ExtractVerifiedTool(archive, tools); return tools;
    }
    public async Task Install(string game, bool uninstall, IProgress<string> progress, CancellationToken token)
    {
        Profile.Verify(game);
        string runtime = RuntimeDirectory(game); Directory.CreateDirectory(runtime);
        string manifest = Path.Combine(runtime, "install-manifest.json");
        if (!uninstall && File.Exists(manifest)) QuarantinePreviousVersion(game, manifest);
        string tools = uninstall ? DataDirectory : await Tools(progress, token);
        progress.Report(uninstall ? "Removendo somente os arquivos do mod…" : "Preparando os scripts a partir da sua instalação…");
        var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true };
        // Windows PowerShell must build its own module path, even when launched from PowerShell 7.
        start.Environment.Remove("PSModulePath"); start.Environment.Remove("PSModuleAnalysisCachePath");
        foreach (string arg in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(assets, "tools", "Install-GameScripts.ps1"),
            "-GameDirectory", Path.GetFullPath(game), "-TtgDirectory", tools, "-RuntimeDirectory", runtime, "-ModVersion", AppRelease.Version }) start.ArgumentList.Add(arg);
        if (uninstall) start.ArgumentList.Add("-Uninstall");
        using var process = Process.Start(start) ?? throw new IOException("Não foi possível abrir o instalador.");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(); Task<string> stderr = process.StandardError.ReadToEndAsync();
        // Finish or roll back the transaction before allowing the UI to close.
        await process.WaitForExitAsync(); _ = await stdout; string failure = await stderr;
        if (process.ExitCode != 0)
        {
            if (failure.Contains("manifesto", StringComparison.OrdinalIgnoreCase)) throw new InstallationException("Há uma instalação anterior ou um arquivo do mod alterado. Nenhum original foi substituído.", "manifest_guard", process.ExitCode);
            if (failure.Contains("Feche esta instala", StringComparison.OrdinalIgnoreCase)) throw new InstallationException("Feche o jogo e tente instalar novamente.", "game_running", process.ExitCode);
            string step = failure.Contains("adaptador externo") ? "compile_bridge" : failure.Contains("compilar scripts") ? "compile_lua" : failure.Contains("empacotar scripts") ? "pack_scripts" : failure.Contains("extrair o bootstrap") ? "extract_bootstrap" : "installer_process";
            throw new InstallationException("A instalação não terminou. Exporte o diagnóstico para investigação.", step, process.ExitCode);
        }
        if (!uninstall && !IsInstalled(game)) throw new IOException("A conferência final da instalação falhou.");
    }
}
