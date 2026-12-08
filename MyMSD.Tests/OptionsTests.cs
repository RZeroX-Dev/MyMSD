using MyMSD.Cli;
using Xunit;

namespace MyMSD.Tests;

public class OptionsTests
{
    [Fact]
    public void Parses_flags()
    {
        var options = Options.Parse(["--json", "--plain", "--no-pause"], out var error);

        Assert.Null(error);
        Assert.True(options.Plain);
        Assert.True(options.Json);
        Assert.False(options.Pause);
    }

    [Fact]
    public void Unknown_option_is_an_error()
    {
        Options.Parse(["--nope"], out var error);

        Assert.NotNull(error);
    }

    [Fact]
    public void Nothing_is_turned_on_by_default()
    {
        var options = Options.Parse([], out var error);

        Assert.Null(error);
        Assert.False(options.Setup);
        Assert.False(options.Reset);
        Assert.False(options.Json);
        Assert.False(options.Verbose);
        Assert.False(options.Plain);
        Assert.False(options.Help);
        Assert.Null(options.Pause);
    }

    [Fact]
    public void Each_flag_turns_on_its_own_setting()
    {
        Assert.True(Options.Parse(["--setup"], out _).Setup);
        Assert.True(Options.Parse(["--reset"], out _).Reset);
        Assert.True(Options.Parse(["--verbose"], out _).Verbose);
        Assert.True(Options.Parse(["--pause"], out _).Pause);
        Assert.True(Options.Parse(["-h"], out _).Help);
        Assert.True(Options.Parse(["-?"], out _).Help);
        Assert.True(Options.Parse(["--help"], out _).Help);
    }

    [Fact]
    public void Options_are_not_case_sensitive()
    {
        var options = Options.Parse(["--SETUP", "--Json"], out var error);

        Assert.Null(error);
        Assert.True(options.Setup);
        Assert.True(options.Json);
    }

    [Fact]
    public void The_last_of_pause_and_no_pause_wins()
    {
        Assert.True(Options.Parse(["--no-pause", "--pause"], out _).Pause);
        Assert.False(Options.Parse(["--pause", "--no-pause"], out _).Pause);
    }

    [Fact]
    public void Parsing_stops_at_the_first_unknown_option_and_names_it()
    {
        var options = Options.Parse(["--json", "--bogus", "--setup"], out var error);

        Assert.Equal("Unknown option: --bogus", error);
        Assert.True(options.Json);
        Assert.False(options.Setup);
    }

    [Theory]
    [InlineData("--setup")]
    [InlineData("--reset")]
    [InlineData("--json")]
    [InlineData("--verbose")]
    [InlineData("--plain")]
    [InlineData("--pause")]
    [InlineData("--no-pause")]
    [InlineData("-h")]
    [InlineData("--help")]
    public void Every_option_the_help_lists_is_accepted(string option)
    {
        Options.Parse([option], out var error);

        Assert.Null(error);
        Assert.Contains(option, Options.HelpText, StringComparison.Ordinal);
    }
}