using System.Diagnostics;
using System.Globalization;
using PokerNight.Multiplayer;

namespace PokerNight.App;

public static class GameLaunch
{
    public static ProcessStartInfo Prepare(GameBuildProfile profile, string gameDirectory, string? registeredSteamDirectory)
    {
        string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameDirectory));
        profile.Verify(directory);
        string appId = profile.AppId.ToString(CultureInfo.InvariantCulture);
        if (registeredSteamDirectory is not null &&
            string.Equals(directory, Path.TrimEndingDirectorySeparator(Path.GetFullPath(registeredSteamDirectory)),
                StringComparison.OrdinalIgnoreCase))
            return new ProcessStartInfo($"steam://run/{appId}") { UseShellExecute = true };

        var start = new ProcessStartInfo(Path.Combine(directory, profile.Executable))
        {
            UseShellExecute = false,
            WorkingDirectory = directory
        };
        // The copied executable still uses the running Steam client for its app context.
        start.Environment["SteamAppId"] = appId;
        start.Environment["SteamGameId"] = appId;
        return start;
    }
}
