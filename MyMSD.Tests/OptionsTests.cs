using MyMSD.Cli;
using Xunit;

namespace MyMSD.Tests;

public class OptionsTests
{
    [Fact]
    public void Parses_flags()
    {
        var o = Options.Parse(["--json", "--plain", "--no-pause"], out var error);

        Assert.Null(error);
        Assert.True(o.Plain);
        Assert.True(o.Json);
        Assert.False(o.Pause);
    }

    [Fact]
    public void Unknown_option_is_an_error()
    {
        Options.Parse(["--nope"], out var error);

        Assert.NotNull(error);
    }
}