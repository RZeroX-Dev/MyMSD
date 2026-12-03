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

        Log.Logger = LoggingConfiguration.CreateLogger(AppPaths.LogDir, options.Verbose);

        using var loggerFactory = LoggerFactory.Create(builder => builder.AddSerilog(Log.Logger, dispose: false));
        var logger = loggerFactory.CreateLogger(nameof(Program));
        logger.LogInformation("MyMSD {Version} starting.", AppInfo.Version);
        var stopwatch = Stopwatch.StartNew();

        Ui.VerboseEnabled = options.Verbose;
        Ui.Progress = ChooseProgressMode(options);

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            if (cts.IsCancellationRequested)
            {
                return; // second Ctrl+C: let the process end
            }

            e.Cancel = true;
            cts.Cancel();
            Ui.Warn("Cancelling... (press Ctrl+C again to force quit)");
        };

        var exitCode = await new App(options, loggerFactory.CreateLogger<App>(), loggerFactory).RunAsync(cts.Token).ConfigureAwait(false);
        logger.LogInformation("Finished with exit code {ExitCode} in {ElapsedMilliseconds} ms.", exitCode, stopwatch.ElapsedMilliseconds);
        Log.CloseAndFlush();

        // Wait for a key so a double-clicked window doesn't vanish. That only happens on Windows, so by
        // default we pause only there, and only in a live terminal (not when output is redirected, e.g.
        // `--json > file`); --pause / --no-pause override that.
        var pause = options.Pause ?? (OperatingSystem.IsWindows() && !Console.IsOutputRedirected);
        if (pause && !Console.IsInputRedirected)
        {
            Console.Error.WriteLine();
            Theme.Err.Write(new Seg("Press any key to exit."));
            Console.ReadKey(intercept: true);
        }

        return exitCode;
    }

    private static ProgressMode ChooseProgressMode(Options options)
    {
        // The spinner redraws one line, which only works on a live terminal and would garble raw dumps.
        return Theme.Err.Unicode && !options.Verbose ? ProgressMode.Spinner : ProgressMode.Lines;
    }
}
