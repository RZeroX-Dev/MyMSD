namespace MyMSD.Infrastructure;

/// <summary>
/// Where the app keeps its files. Uses the local (non-roaming) profile folder so nothing is
/// synced between machines by a roaming profile.
/// </summary>
internal static class AppPaths
{
    public static string DataDir { get; } = Ensure(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyMSD"));

    public static string Settings => Path.Combine(DataDir, "settings.json");
    public static string Device => Path.Combine(DataDir, "device.json");
    public static string LastSnapshot => Path.Combine(DataDir, "last-snapshot.json");
    public static string LogDir => Path.Combine(DataDir, "logs");

    private static string Ensure(string path)
    {
        Directory.CreateDirectory(path);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }
}