namespace MSD.Cli;

internal sealed class Options
{
    public bool Setup { get; private set; }
    public bool Reset { get; private set; }
    public bool Json { get; private set; }
    public bool Verbose { get; private set; }
    public bool Plain { get; private set; }
    public bool Help { get; private set; }

    /// <summary>null = decide automatically (pause at the end unless output is redirected).</summary>
    public bool? Pause { get; private set; }

    public const string HelpText = """
        MSD - check My MSD benefits, payments and appointments

        Usage: MSD [options]

          --setup           Enter or change your details, then verify this device
          --reset           Forget the verified device and the saved snapshot (settings are kept)
          --json            Print the result as JSON on stdout (diagnostics stay on stderr)
          --verbose         Also print raw server responses (contains personal data) and write
                            debug detail to the log
          --plain           No colour, boxes or spinner (also automatic when output is redirected
                            or TERM=dumb; NO_COLOR turns off colour only)
          --pause           Always wait for a key press before exiting
          --no-pause        Never wait for a key press (by default it waits, unless output is redirected)
          -h, --help        Show this help

        Exit codes: 0 ok, 2 not set up, 3 device needs verifying, 4 service/network problem,
                    5 login or code rejected, 64 bad arguments, 130 cancelled.
        """;

    public static Options Parse(string[] args, out string? error)
    {
        var o = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--setup": o.Setup = true; break;
                case "--reset": o.Reset = true; break;
                case "--json": o.Json = true; break;
                case "--verbose": o.Verbose = true; break;
                case "--plain": o.Plain = true; break;
                case "--pause": o.Pause = true; break;
                case "--no-pause": o.Pause = false; break;
                case "-h":
                case "-?":
                case "--help":
                    o.Help = true;
                    break;
                default:
                    error = $"Unknown option: {args[i]}";
                    return o;
            }
        }

        error = null;
        return o;
    }
}