using System.Text;

namespace MyMSD.Cli;

/// <summary>A piece of text with an optional colour (null = the terminal's default colour).</summary>
internal readonly record struct Seg(string Text, ConsoleColor? Color = null);

/// <summary>
/// Everything about how output looks: colours, box-drawing and status glyphs, with plain-ASCII
/// fallbacks. Uses only <see cref="ConsoleColor"/>, so it works in any console on Windows, Linux or macOS (no ANSI/VT needed).
/// There is one theme for stdout (the report) and one for stderr (progress, prompts, messages),
/// because either can be redirected independently.
/// </summary>
internal sealed class Theme(bool color, bool unicode, bool isError = false, TextWriter? writer = null, int? width = null)
{
    private readonly bool _color = color;
    private readonly bool _isError = isError;
    private readonly TextWriter? _writer = writer;
    private readonly int? _fixedWidth = width;

    public static Theme Out { get; private set; } = new(color: false, unicode: false);

    public static Theme Err { get; private set; } = new(color: false, unicode: false, isError: true);

    /// <summary>
    /// Call once at start-up. Colour and Unicode are off when that stream is redirected, when
    /// `--plain` is given, when NO_COLOR is set (colour only), or when TERM=dumb.
    /// </summary>
    public static void Init(bool plain)
    {
        plain |= string.Equals(Environment.GetEnvironmentVariable("TERM"), "dumb", StringComparison.OrdinalIgnoreCase);
        var noColor = plain || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"));

        Out = new Theme(!noColor && !Console.IsOutputRedirected, !plain && !Console.IsOutputRedirected);
        Err = new Theme(!noColor && !Console.IsErrorRedirected, !plain && !Console.IsErrorRedirected, isError: true);
    }

    public bool Unicode { get; } = unicode;

    // Glyphs
    public string TopLeft => Unicode ? "╭" : "+";
    public string TopRight => Unicode ? "╮" : "+";
    public string BottomLeft => Unicode ? "╰" : "+";
    public string BottomRight => Unicode ? "╯" : "+";
    public char Horizontal => Unicode ? '─' : '-';
    public string Vertical => Unicode ? "│" : "|";
    public string Dot => Unicode ? "●" : "*";
    public string Ok => Unicode ? "✓" : "OK";
    public string Fail => Unicode ? "✗" : "x";
    public string Warn => Unicode ? "▲" : "!";
    public string Sep => Unicode ? "·" : "-";
    public string Ellipsis => Unicode ? "…" : "...";
    public string Mask => Unicode ? "•" : "*";

    public string[] SpinnerFrames => Unicode
        ? ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"]
        : ["|", "/", "-", "\\"];

    private TextWriter Writer => _writer ?? (_isError ? Console.Error : Console.Out);

    private bool Redirected => _isError ? Console.IsErrorRedirected : Console.IsOutputRedirected;

    public int Width
    {
        get
        {
            if (_fixedWidth is { } fixedWidth)
            {
                return fixedWidth;
            }

            if (Redirected)
            {
                return 80;
            }

            try
            {
                // One column short of the window: a line that fills the whole width makes the Windows
                // console wrap early, and the newline that follows then leaves a blank line.
                return Math.Clamp(Console.WindowWidth - 1, 50, 100);
            }
            catch (Exception ex) when (ex is IOException or PlatformNotSupportedException)
            {
                return 80;
            }
        }
    }

    public void Write(params Seg[] segments)
    {
        var writer = Writer;
        foreach (var segment in segments)
        {
            if (_color && segment.Color is { } colour)
            {
                Console.ForegroundColor = colour;
                writer.Write(segment.Text);
                Console.ResetColor();
            }
            else
            {
                writer.Write(segment.Text);
            }
        }
    }

    public void WriteLine(params Seg[] segments)
    {
        Write(segments);
        Writer.WriteLine();
    }

    /// <summary>A rounded box with an optional title. Lines longer than the box are cut with an ellipsis.</summary>
    public void Panel(string? title, ConsoleColor border, IReadOnlyList<Seg[]> lines)
    {
        var panelWidth = Width;
        var innerWidth = panelWidth - 4;
        var edge = new string(Horizontal, panelWidth - 2);

        if (string.IsNullOrEmpty(title))
        {
            WriteLine(new Seg($"{TopLeft}{edge}{TopRight}", border));
        }
        else
        {
            var fillWidth = Math.Max(1, panelWidth - 5 - title.Length);
            WriteLine(
                new Seg($"{TopLeft}{Horizontal} ", border),
                new Seg(title, border),
                new Seg($" {new string(Horizontal, fillWidth)}{TopRight}", border));
        }

        foreach (var line in lines)
        {
            var fitted = Fit(line, innerWidth);
            var usedWidth = fitted.Sum(segment => segment.Text.Length);
            var padding = new string(' ', Math.Max(0, innerWidth - usedWidth));
            var rowSegments = new List<Seg> { new($"{Vertical} ", border) };
            rowSegments.AddRange(fitted);
            rowSegments.Add(new Seg($"{padding} "));
            rowSegments.Add(new Seg(Vertical, border));
            WriteLine([.. rowSegments]);
        }

        WriteLine(new Seg($"{BottomLeft}{edge}{BottomRight}", border));
    }

    /// <summary>Greedy word wrap. A single word longer than <paramref name="width"/> is left whole.</summary>
    public static IEnumerable<string> Wrap(string text, int width)
    {
        var line = new StringBuilder();
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > width)
            {
                yield return line.ToString();
                line.Clear();
            }

            if (line.Length > 0)
            {
                line.Append(' ');
            }

            line.Append(word);
        }

        if (line.Length > 0)
        {
            yield return line.ToString();
        }
    }

    private IReadOnlyList<Seg> Fit(Seg[] line, int maxWidth)
    {
        if (line.Sum(segment => segment.Text.Length) <= maxWidth)
        {
            return line;
        }

        var result = new List<Seg>();
        var remaining = maxWidth - Ellipsis.Length;
        foreach (var segment in line)
        {
            if (remaining <= 0)
            {
                break;
            }

            if (segment.Text.Length <= remaining)
            {
                result.Add(segment);
                remaining -= segment.Text.Length;
            }
            else
            {
                result.Add(segment with { Text = segment.Text[..remaining] });
                remaining = 0;
            }
        }

        result.Add(new Seg(Ellipsis));
        return result;
    }
}