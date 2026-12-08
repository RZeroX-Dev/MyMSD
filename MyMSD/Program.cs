using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Serilog;
using MyMSD.Cli;
using MyMSD.Infrastructure;

namespace MyMSD;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var options = Options.Parse(args, out var error);

        // Box-drawing characters and the spinner need UTF-8 output.
        try
        {
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
        catch (Exception ex) when (ex is IOException or PlatformNotSupportedException)
        {
            // No real console attached; nothing to configure.
        }

        Theme.Init(options.Plain);

        if (error is not null)
        {
            Ui.Error(error);
            Console.Error.WriteLine(Options.HelpText);
            return ExitCodes.Usage;
        }

        if (options.Help)
        {
            Console.Out.WriteLine(Options.HelpText);
            return ExitCodes.Ok;
        }

        Log.Logger = LoggingConfiguration.CreateLogger(AppPaths.Files.LogDir, options.Verbose);

        using var loggerFactory = LoggerFactory.Create(builder => builder.AddSerilog(Log.Logger, dispose: false));
        var logger = loggerFactory.CreateLogger(nameof(Program));
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("MyMSD {Version} starting.", typeof(Program).Assembly.GetName().Version!.ToString(3));
        }

        var stopwatch = Stopwatch.StartNew();

        Ui.VerboseEnabled = options.Verbose;
        Ui.Progress = ChooseProgressMode(Theme.Err.Unicode, options.Verbose);

        using var cancellationSource = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            if (cancellationSource.IsCancellationRequested)
            {
                return; // second Ctrl+C: let the process end
            }

            e.Cancel = true;
            cancellationSource.Cancel();
            Ui.Warn("Cancelling... (press Ctrl+C again to force quit)");
        };

        var exitCode = await new App(options, loggerFactory.CreateLogger<App>(), loggerFactory).RunAsync(cancellationSource.Token).ConfigureAwait(false);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Finished with exit code {ExitCode} in {ElapsedMilliseconds} ms.", exitCode, stopwatch.ElapsedMilliseconds);
        }

        Log.CloseAndFlush();

        // Wait for a key so a double-clicked window doesn't vanish. That only happens on Windows, so by
        // default we pause only there, and only in a live terminal (not when output is redirected, e.g.
        // `--json > file`); --pause / --no-pause override that.
        if (ShouldPause(options, OperatingSystem.IsWindows(), Console.IsOutputRedirected, Console.IsInputRedirected))
        {
            Console.Error.WriteLine();
            Theme.Err.Write(new Seg("Press any key to exit."));
            Console.ReadKey(intercept: true);
        }

        return exitCode;
    }

    /// <summary>
    /// Whether to wait for a key press before exiting. Without --pause or --no-pause that is on Windows
    /// only, and only when output is not redirected. It never waits when input is redirected, because
    /// no one could press a key.
    /// </summary>
    internal static bool ShouldPause(Options options, bool isWindows, bool outputRedirected, bool inputRedirected) =>
        (options.Pause ?? (isWindows && !outputRedirected)) && !inputRedirected;

    /// <summary>The spinner redraws one line, which only works on a live terminal and would garble raw dumps (--verbose).</summary>
    internal static ProgressMode ChooseProgressMode(bool unicodeTerminal, bool verbose) =>
        unicodeTerminal && !verbose ? ProgressMode.Spinner : ProgressMode.Lines;
}
