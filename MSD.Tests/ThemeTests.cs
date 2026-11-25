using MSD.Cli;
using Xunit;

namespace MSD.Tests;

public class ThemeTests
{
    private static (Theme Theme, StringWriter Writer) Make(bool unicode, int width = 40)
    {
        var writer = new StringWriter();
        return (new Theme(color: false, unicode: unicode, writer: writer, width: width), writer);
    }

    private static readonly string[] WrappedWords = ["one two", "three", "four"];
    private static readonly string[] OverlongWord = ["abcdefghijkl"];

    private static string[] Lines(StringWriter writer) =>
        writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_panel_line_is_exactly_as_wide_as_the_panel(bool unicode)
    {
        var (theme, writer) = Make(unicode);

        theme.Panel(
            "Benefits",
            ConsoleColor.Cyan,
            [
                [new Seg("short")],
                [new Seg("a much longer line that has to be cut because it will not fit in the box")],
                [],
            ]);

        var lines = Lines(writer);
        Assert.Equal(5, lines.Length); // top, three content lines, bottom
        Assert.All(lines, line => Assert.Equal(40, line.Length));
    }

    [Fact]
    public void Panel_title_is_shown_and_overlong_lines_get_an_ellipsis()
    {
        var (theme, writer) = Make(unicode: false);

        theme.Panel("Title", ConsoleColor.Cyan, [[new Seg(new string('x', 100))]]);

        var lines = Lines(writer);
        Assert.Contains("Title", lines[0]);
        Assert.Contains("...", lines[1]);
    }

    [Fact]
    public void Panel_without_a_title_has_a_plain_top_border()
    {
        var (theme, writer) = Make(unicode: false);

        theme.Panel(null, ConsoleColor.Cyan, [[new Seg("hello")]]);

        Assert.Equal("+" + new string('-', 38) + "+", Lines(writer)[0]);
    }

    [Fact]
    public void Plain_theme_uses_ascii_glyphs()
    {
        var (theme, _) = Make(unicode: false);

        Assert.Equal("OK", theme.Ok);
        Assert.Equal("x", theme.Fail);
        Assert.Equal('-', theme.Horizontal);
        Assert.All(theme.SpinnerFrames, frame => Assert.True(frame.All(char.IsAscii)));
    }

    [Fact]
    public void Wrap_breaks_on_word_boundaries()
    {
        var lines = Theme.Wrap("one two three four", 9).ToArray();

        Assert.Equal(WrappedWords, lines);
    }

    [Fact]
    public void Wrap_keeps_an_overlong_word_whole_and_handles_empty_text()
    {
        Assert.Equal(OverlongWord, Theme.Wrap("abcdefghijkl", 5).ToArray());
        Assert.Empty(Theme.Wrap("   ", 5).ToArray());
    }
}