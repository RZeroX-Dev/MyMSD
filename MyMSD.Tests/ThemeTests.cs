using MyMSD.Cli;
using Xunit;

namespace MyMSD.Tests;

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

        Assert.Equal($"+{new string('-', 38)}+", Lines(writer)[0]);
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

    [Fact]
    public void Plain_theme_covers_every_glyph_with_ascii()
    {
        var (theme, _) = Make(unicode: false);

        Assert.False(theme.Unicode);
        Assert.Equal("*", theme.Dot);
        Assert.Equal("!", theme.Warn);
        Assert.Equal("-", theme.Sep);
        Assert.Equal("*", theme.Mask);
        Assert.Equal("...", theme.Ellipsis);
        Assert.Equal("|", theme.Vertical);
        Assert.Equal("+", theme.TopLeft);
    }

    [Fact]
    public void Unicode_theme_uses_single_character_glyphs_so_the_box_widths_add_up()
    {
        var (theme, _) = Make(unicode: true);

        string[] glyphs =
        [
            theme.TopLeft, theme.TopRight, theme.BottomLeft, theme.BottomRight, theme.Vertical,
            theme.Dot, theme.Ok, theme.Fail, theme.Warn, theme.Sep, theme.Ellipsis, theme.Mask,
        ];

        Assert.True(theme.Unicode);
        Assert.All(glyphs, glyph => Assert.Equal(1, glyph.Length));
        Assert.All(theme.SpinnerFrames, frame => Assert.Equal(1, frame.Length));
        Assert.Equal("\u2713", theme.Ok);
        Assert.Equal("\u2717", theme.Fail);
        Assert.Equal("\u2026", theme.Ellipsis);
        Assert.Equal('\u2500', theme.Horizontal);
    }

    [Fact]
    public void A_line_made_of_several_pieces_is_cut_part_way_through_a_piece()
    {
        var (theme, writer) = Make(unicode: false); // 40 wide, so 36 usable columns

        theme.Panel(null, ConsoleColor.Cyan, [[new Seg(new string('a', 30)), new Seg(new string('b', 30))]]);

        var line = Lines(writer)[1];
        Assert.Equal(40, line.Length);
        Assert.Contains(new string('a', 30) + "bbb...", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Pieces_after_the_cut_are_dropped()
    {
        var (theme, writer) = Make(unicode: false);

        theme.Panel(null, ConsoleColor.Cyan, [[new Seg(new string('x', 50)), new Seg("never shown")]]);

        var line = Lines(writer)[1];
        Assert.Equal(40, line.Length);
        Assert.DoesNotContain("never shown", line, StringComparison.Ordinal);
        Assert.Contains(new string('x', 33) + "...", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Coloured_text_is_still_written_in_full()
    {
        var writer = new StringWriter();
        var theme = new Theme(color: true, unicode: false, writer: writer, width: 40);

        theme.WriteLine(new Seg("red", ConsoleColor.Red), new Seg(" and plain"));

        Assert.Equal($"red and plain{Environment.NewLine}", writer.ToString());
    }
}