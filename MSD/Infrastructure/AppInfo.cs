using System.Reflection;

namespace MSD.Infrastructure;

internal static class AppInfo
{
    public static string Version { get; } = ReadVersion();

    /// <summary>The User-Agent sent to My MSD.</summary>
    public static string UserAgent => $"MSD/{Version}";

    private static string ReadVersion()
    {
        var info = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrWhiteSpace(info))
        {
            return "1.0.0";
        }

        // "1.0.0+abc123" -> "1.0.0"
        var plus = info.IndexOf('+', StringComparison.Ordinal);
        return plus >= 0 ? info[..plus] : info;
    }
}