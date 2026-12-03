namespace MyMSD.Cli;

internal sealed class Options
{
    public bool Setup { get; private set; }
    public bool Reset { get; private set; }
    public bool Json { get; private set; }
    public bool Verbose { get; private set; }
    public bool Plain { get; private set; }
    public bool Help { get; private set; }

    /// <summary>null = decide automatically (on Windows, pause at the end unless output is redirected; never on other systems).</summary>
    public bool? Pause { get; private set; }

    public const string HelpText = """
        MyMSD - check MyMSD benefits, payments and appointments

        Usage: MyMSD [options]

          --setup           Enter or change your details, then verify this device
          --reset           Forget the verified device and the saved snapshot (settings are kept)
          --json            Print the result as JSON on stdout (diagnostics stay on stderr)
          --verbose         Also print raw server responses (contains personal data) and write
                            debug detail to the log
          --plain           No colour, boxes or spinner (also automatic when output is redirected
                            or TERM=dumb; NO_COLOR turns off colour only)
          --pause           Always wait for a key press before exiting
          --no-pause        Never wait for a key press (on Windows it waits by default, unless output is redirected)
          -h, --help        Show this help

        Exit codes: 0 ok, 2 not set up, 3 device needs verifying, 4 service/network problem,
                    5 login or code rejected, 64 bad arguments, 130 cancelled.
        """;

    public static Options Parse(string[] args, out string? error)
    {
        var parsed = new Options();
        foreach (var arg in args)
        {
            switch (arg.ToLowerInvariant())
            {
                case "--setup": parsed.Setup = true; break;
                case "--reset": parsed.Reset = true; break;
                case "--json": parsed.Json = true; break;
                case "--verbose": parsed.Verbose = true; break;
                case "--plain": parsed.Plain = true; break;
                case "--pause": parsed.Pause = true; break;
                case "--no-pause": parsed.Pause = false; break;
                case "-h":
                case "-?":
                case "--help":
                    parsed.Help = true;
                    break;
                default:
                    error = $"Unknown option: {arg}";
                    return parsed;
            }
        }

        error = null;
        return parsed;
    }
}