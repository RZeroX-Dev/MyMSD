using System.Text;
using MyMSD.Infrastructure;

namespace MyMSD.Cli;

internal enum ProgressMode
{
    /// <summary>One "✓ Signing in" line per finished step.</summary>
    Lines,

    /// <summary>An animated spinner while a step runs, then a "✓ ..." line.</summary>
    Spinner,
}

/// <summary>
/// Console messages, prompts and progress. Everything except the report goes to stderr, so stdout
/// stays clean for `--json` and for redirecting to a file.
/// </summary>
internal static class Ui
{
    public static bool VerboseEnabled { get; set; }

    public static ProgressMode Progress { get; set; } = ProgressMode.Lines;

    /// <summary>False when input is redirected or there is no console, so a prompt could never be answered.</summary>
    public static bool CanPrompt { get; set; } = !Console.IsInputRedirected;

    /// <summary>
    /// Read a secret as a whole line instead of key by key (which is what shows a bullet per character).
    /// True whenever input is redirected, since there are no key presses to read then.
    /// </summary>
    public static bool SecretsAsLines { get; set; } = Console.IsInputRedirected;

    private static Theme Err => Theme.Err;

    // ---- Messages -------------------------------------------------------------------------

    public static void Status(string message) => Err.WriteLine(new Seg(message));

    // Application and service events are logged through ILogger<T>; console presentation stays separate.

    public static void Info(string message)
    {
        Err.WriteLine(new Seg($"{Err.Dot} ", ConsoleColor.Cyan), new Seg(message));
    }

    public static void Success(string message)
    {
        Err.WriteLine(new Seg($"{Err.Ok} ", ConsoleColor.Green), new Seg(message));
    }

    public static void Warn(string message)
    {
        Err.WriteLine(new Seg($"{Err.Warn} ", ConsoleColor.Yellow), new Seg(message));
    }

    public static void Error(string message)
    {
        Err.WriteLine(new Seg($"{Err.Fail} ", ConsoleColor.Red), new Seg(message, ConsoleColor.Red));
    }

    /// <summary>Raw server responses. May contain personal data, so only shown with --verbose.</summary>
    public static void Verbose(string title, string body)
    {
        if (VerboseEnabled)
        {
            Err.WriteLine(new Seg($"--- {title} ---"));
            Err.WriteLine(new Seg(body));
        }
    }

    // ---- Prompts --------------------------------------------------------------------------

    public static string Prompt(string label, string? defaultValue = null)
    {
        Err.Write(new Seg("? ", ConsoleColor.Cyan), new Seg(label));
        if (!string.IsNullOrEmpty(defaultValue))
        {
            Err.Write(new Seg($" [{defaultValue}]"));
        }

        Err.Write(new Seg(": "));

        var raw = Console.ReadLine() ?? throw new UserCancelledException("Input was closed.");
        var line = raw.Trim();
        return line.Length == 0 && defaultValue is not null ? defaultValue : line;
    }

    public static bool Confirm(string question, bool defaultYes)
    {
        Err.Write(
            new Seg("? ", ConsoleColor.Cyan),
            new Seg(question),
            new Seg(defaultYes ? " (Y/n) " : " (y/N) "));

        var answer = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(answer))
        {
            return defaultYes;
        }

        return answer.StartsWith('y') || answer.StartsWith('Y');
    }

    /// <summary>Reads a secret, showing a bullet per character instead of the character itself.</summary>
    public static string ReadSecret(string label)
    {
        Err.Write(new Seg("? ", ConsoleColor.Cyan), new Seg(label), new Seg(": "));
        if (SecretsAsLines)
        {
            return (Console.ReadLine() ?? string.Empty).Trim();
        }

        var secret = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (secret.Length > 0)
                {
                    secret.Length--;
                    Console.Error.Write("\b \b");
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                secret.Append(key.KeyChar);
                Console.Error.Write(Err.Mask);
            }
        }

        Console.Error.WriteLine();
        return secret.ToString().Trim();
    }

    // ---- Progress -------------------------------------------------------------------------

    public static Task WorkAsync(string message, Func<Task> work) =>
        WorkAsync<object?>(message, async () =>
        {
            await work().ConfigureAwait(false);
            return null;
        });

    /// <summary>
    /// Runs one step with feedback: an animated spinner, then "✓ message" (or "✗ message" if it throws).
    /// Don't prompt or print from inside <paramref name="work"/> while the spinner is on.
    /// </summary>
    public static async Task<T> WorkAsync<T>(string message, Func<Task<T>> work)
    {
        switch (Progress)
        {
            case ProgressMode.Lines:
                {
                    var result = await work().ConfigureAwait(false);
                    Success(message);
                    return result;
                }
        }

        var theme = Err;
        var frames = theme.SpinnerFrames;
        using var stopSignal = new CancellationTokenSource();
        SetCursorVisible(false);

        var spinner = Task.Run(async () =>
        {
            var frameIndex = 0;
            while (!stopSignal.IsCancellationRequested)
            {
                Console.Error.Write("\r");
                theme.Write(new Seg(frames[frameIndex++ % frames.Length], ConsoleColor.Cyan), new Seg($" {message}..."));
                await Task.Delay(80).ConfigureAwait(false);
            }
        });

        async Task StopAsync()
        {
            stopSignal.Cancel();
            await spinner.ConfigureAwait(false);
            Console.Error.Write($"\r{new string(' ', message.Length + 8)}\r");
            SetCursorVisible(true);
        }

        T value;
        try
        {
            value = await work().ConfigureAwait(false);
        }
        catch
        {
            await StopAsync().ConfigureAwait(false);
            theme.WriteLine(new Seg($"{theme.Fail} ", ConsoleColor.Red), new Seg(message));
            throw;
        }

        await StopAsync().ConfigureAwait(false);
        Success(message);
        return value;
    }

    private static void SetCursorVisible(bool visible)
    {
        try
        {
            Console.CursorVisible = visible;
        }
        catch (Exception ex) when (ex is IOException or PlatformNotSupportedException or InvalidOperationException)
        {
            // No real console (or a platform that can't hide the cursor): nothing to do.
        }
    }
}