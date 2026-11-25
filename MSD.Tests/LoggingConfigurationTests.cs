using MSD.Infrastructure;
using Serilog.Events;
using Xunit;

namespace MSD.Tests;

public sealed class LoggingConfigurationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "msd-serilog-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Writes_information_and_exception_details_to_a_daily_log_file()
    {
        var logger = LoggingConfiguration.CreateLogger(_directory, verbose: false);
        logger.Information("MSD test started");
        logger.Error(new InvalidOperationException("test failure"), "MSD test failed");
        logger.Dispose();

        var file = Assert.Single(Directory.GetFiles(_directory, "msd-*.log"));
        var contents = File.ReadAllText(file);
        Assert.Contains("[INF] MSD test started", contents, StringComparison.Ordinal);
        Assert.Contains("[ERR] MSD test failed", contents, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException: test failure", contents, StringComparison.Ordinal);
    }

    [Fact]
    public void Debug_events_are_only_enabled_in_verbose_mode()
    {
        using var normalLogger = LoggingConfiguration.CreateLogger(_directory, verbose: false);
        Assert.False(normalLogger.IsEnabled(LogEventLevel.Debug));

        using var verboseLogger = LoggingConfiguration.CreateLogger(_directory, verbose: true);
        Assert.True(verboseLogger.IsEnabled(LogEventLevel.Debug));
    }
}