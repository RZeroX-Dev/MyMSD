namespace MyMSD.Infrastructure;

/// <summary>
/// Where the app keeps its files. Uses the local (non-roaming) profile folder so nothing is
/// synced between machines by a roaming profile.
/// </summary>
internal static class AppPaths
{
    public static string DataDir { get; } = Ensure(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyMSD"));

    /// <summary>The files inside <see cref="DataDir"/>.</summary>
    public static AppFiles Files { get; } = AppFiles.In(DataDir);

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

/// <summary>
/// The files the app reads and writes. The program uses <see cref="AppPaths.Files"/>; tests use
/// <see cref="In"/> with a temporary folder so they never touch the real data folder.
/// </summary>
internal sealed record AppFiles(string Settings, string Device, string LastSnapshot, string LogDir)
{
    public static AppFiles Default => AppPaths.Files;

    public static AppFiles In(string folder) => new(
        Path.Combine(folder, "settings.json"),
        Path.Combine(folder, "device.json"),
        Path.Combine(folder, "last-snapshot.json"),
        Path.Combine(folder, "logs"));
}
