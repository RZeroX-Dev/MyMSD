using System.Reflection;

namespace MSD.Infrastructure;

internal static class AppInfo
{
    public static string Version { get; } = ReadVersion();

    /// <summary>The User-Agent sent to My MSD.</summary>
    public static string UserAgent => $"MSD/{Version}";

    private static string ReadVersion()
    {
        var informationalVersion = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            return "1.0.0";
        }

        // "1.0.0+abc123" -> "1.0.0"
        var buildMetadataStart = informationalVersion.IndexOf('+', StringComparison.Ordinal);
        return buildMetadataStart >= 0 ? informationalVersion[..buildMetadataStart] : informationalVersion;
    }
}