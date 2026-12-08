using MyMSD.Cli;
using Xunit;

namespace MyMSD.Tests;

public class ProgramTests
{
    private static Options Parse(string flag)
    {
        string[] args = flag.Length == 0 ? [] : [flag];
        return Options.Parse(args, out _);
    }

    [Theory]
    // No flag: wait only on Windows, in a live terminal.
    [InlineData("", true, false, false, true)]
    [InlineData("", true, true, false, false)]
    [InlineData("", false, false, false, false)]
    [InlineData("", false, true, false, false)]
    // --pause waits anywhere, even when output is redirected.
    [InlineData("--pause", false, false, false, true)]
    [InlineData("--pause", false, true, false, true)]
    // --no-pause never waits.
    [InlineData("--no-pause", true, false, false, false)]
    // Nobody can press a key when input is redirected, so it never waits then.
    [InlineData("", true, false, true, false)]
    [InlineData("--pause", true, false, true, false)]
    public void Pausing_before_exit_follows_the_flags_and_the_platform(
        string flag, bool isWindows, bool outputRedirected, bool inputRedirected, bool expected)
    {
        Assert.Equal(expected, MyMSD.Program.ShouldPause(Parse(flag), isWindows, outputRedirected, inputRedirected));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void The_spinner_is_only_used_on_a_live_terminal_and_not_with_verbose(bool unicodeTerminal, bool verbose, bool expectSpinner)
    {
        var expected = expectSpinner ? ProgressMode.Spinner : ProgressMode.Lines;

        Assert.Equal(expected, MyMSD.Program.ChooseProgressMode(unicodeTerminal, verbose));
    }
}
