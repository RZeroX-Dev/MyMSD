using MyMSD.Cli;
using MyMSD.Infrastructure;
using Xunit;

namespace MyMSD.Tests;

[Collection("Console")]
public class UiTests
{
    [Fact]
    public void Each_kind_of_message_has_its_own_marker_and_goes_to_standard_error()
    {
        using var console = new ConsoleCapture();

        Ui.Status("a status");
        Ui.Info("some info");
        Ui.Success("it worked");
        Ui.Warn("be careful");
        Ui.Error("it broke");

        Assert.Contains("a status", console.Error);
        Assert.Contains("* some info", console.Error);
        Assert.Contains("OK it worked", console.Error);
        Assert.Contains("! be careful", console.Error);
        Assert.Contains("x it broke", console.Error);
        Assert.Equal("", console.Out);
    }

    [Fact]
    public void Raw_responses_are_only_shown_with_verbose()
    {
        using var console = new ConsoleCapture();

        Ui.Verbose("GET /rest/client -> 200", "raw body");
        Assert.DoesNotContain("raw body", console.Error);

        Ui.VerboseEnabled = true;
        Ui.Verbose("GET /rest/client -> 200", "raw body");
        Assert.Contains("--- GET /rest/client -> 200 ---", console.Error);
        Assert.Contains("raw body", console.Error);
    }

    [Fact]
    public void Prompt_returns_what_was_typed_without_the_spaces_round_it()
    {
        using var console = new ConsoleCapture(input: "  typed  \n");

        var answer = Ui.Prompt("Client number");

        Assert.Equal("typed", answer);
        Assert.Contains("? Client number: ", console.Error);
    }

    [Fact]
    public void Prompt_shows_the_default_and_uses_it_when_nothing_is_typed()
    {
        using var console = new ConsoleCapture(input: "\n");

        var answer = Ui.Prompt("Client number", "123456789");

        Assert.Equal("123456789", answer);
        Assert.Contains("[123456789]", console.Error);
    }

    [Fact]
    public void Prompt_without_a_default_returns_blank_text_for_a_blank_answer()
    {
        using var console = new ConsoleCapture(input: "\n");

        Assert.Equal("", Ui.Prompt("Client number"));
    }

    [Fact]
    public void Prompt_gives_up_when_the_input_has_ended()
    {
        using var console = new ConsoleCapture(input: "");

        var exception = Assert.Throws<UserCancelledException>(() => Ui.Prompt("Client number"));

        Assert.Equal("Input was closed.", exception.Message);
    }

    [Theory]
    [InlineData("y\n", false, true)]
    [InlineData("Y\n", false, true)]
    [InlineData("yes\n", false, true)]
    [InlineData("n\n", true, false)]
    [InlineData("no\n", true, false)]
    [InlineData("maybe\n", true, false)]
    [InlineData("\n", true, true)]
    [InlineData("\n", false, false)]
    [InlineData("", true, true)]
    [InlineData("", false, false)]
    public void Confirm_reads_yes_or_no_and_falls_back_to_the_default(string typed, bool defaultYes, bool expected)
    {
        using var console = new ConsoleCapture(input: typed);

        Assert.Equal(expected, Ui.Confirm("Carry on?", defaultYes));
        Assert.Contains(defaultYes ? "(Y/n)" : "(y/N)", console.Error);
    }

    [Fact]
    public void A_secret_is_read_as_a_line_when_input_is_redirected()
    {
        using var console = new ConsoleCapture(input: "  654321  \n");

        var secret = Ui.ReadSecret("PIN");

        Assert.Equal("654321", secret);
        Assert.Contains("? PIN: ", console.Error);
        Assert.DoesNotContain("654321", console.Error);
    }

    [Fact]
    public void A_secret_with_nothing_typed_is_empty()
    {
        using var console = new ConsoleCapture(input: "");

        Assert.Equal("", Ui.ReadSecret("PIN"));
    }

    [Fact]
    public async Task Work_in_lines_mode_returns_the_result_and_prints_a_tick_line()
    {
        using var console = new ConsoleCapture();

        var result = await Ui.WorkAsync("Loading", () => Task.FromResult(42));
        await Ui.WorkAsync("Saving", () => Task.CompletedTask);

        Assert.Equal(42, result);
        Assert.Contains("OK Loading", console.Error);
        Assert.Contains("OK Saving", console.Error);
    }

    [Fact]
    public async Task Work_that_fails_in_lines_mode_passes_the_error_on_without_a_tick()
    {
        using var console = new ConsoleCapture();
        static Task Failing() => throw new InvalidOperationException("nope");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Ui.WorkAsync("Loading", Failing));

        Assert.DoesNotContain("OK Loading", console.Error);
    }

    [Fact]
    public async Task Work_with_a_spinner_returns_the_result_and_ends_with_a_tick_line()
    {
        using var console = new ConsoleCapture();
        Ui.Progress = ProgressMode.Spinner;

        var result = await Ui.WorkAsync("Checking", async () =>
        {
            await Task.Delay(200);
            return 7;
        });

        Assert.Equal(7, result);
        Assert.Contains("OK Checking", console.Error);
    }

    [Fact]
    public async Task Work_with_a_spinner_that_fails_shows_a_cross_and_passes_the_error_on()
    {
        using var console = new ConsoleCapture();
        Ui.Progress = ProgressMode.Spinner;
        static async Task Failing()
        {
            await Task.Delay(50);
            throw new InvalidOperationException("nope");
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => Ui.WorkAsync("Checking", Failing));

        Assert.Contains("x Checking", console.Error);
        Assert.DoesNotContain("OK Checking", console.Error);
    }
}
