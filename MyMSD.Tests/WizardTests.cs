using MyMSD.Cli;
using MyMSD.Infrastructure;
using MyMSD.Storage;
using Xunit;

namespace MyMSD.Tests;

[Collection("Console")]
public class WizardTests
{
    [Fact]
    public void Asks_for_each_detail_and_returns_them()
    {
        using var console = new ConsoleCapture(input: "123456789\n20/03/1997\ny\n654321\n");

        var settings = Wizard.Run(new Settings());

        Assert.Equal("123456789", settings.ClientNumber);
        Assert.Equal("20/03/1997", settings.DateOfBirth);
        Assert.True(settings.RememberPin);
        Assert.Equal("654321", settings.Pin);
        Assert.Contains("MyMSD setup", console.Error);
    }

    [Fact]
    public void Keeps_asking_until_the_client_number_is_filled_in()
    {
        using var console = new ConsoleCapture(input: "\n\n123456789\n20/03/1997\nn\n");

        var settings = Wizard.Run(new Settings());

        Assert.Equal("123456789", settings.ClientNumber);
    }

    [Fact]
    public void An_invalid_date_of_birth_is_refused_and_asked_for_again()
    {
        using var console = new ConsoleCapture(input: "123456789\n31/02/1997\n20/03/1997\nn\n");

        var settings = Wizard.Run(new Settings());

        Assert.Equal("20/03/1997", settings.DateOfBirth);
        Assert.Contains("isn't a valid date", console.Error);
    }

    [Fact]
    public void Answering_no_to_saving_the_pin_removes_any_saved_pin_and_asks_nothing_more()
    {
        using var console = new ConsoleCapture(input: "\n\nn\n");
        var existing = new Settings { ClientNumber = "123456789", DateOfBirth = "20/03/1997", Pin = "111111", RememberPin = true };

        var settings = Wizard.Run(existing);

        Assert.False(settings.RememberPin);
        Assert.Equal("", settings.Pin);
        Assert.Equal("123456789", settings.ClientNumber); // blank answers keep what was there
        Assert.Equal("20/03/1997", settings.DateOfBirth);
    }

    [Fact]
    public void Pressing_enter_at_the_pin_prompt_keeps_the_saved_pin()
    {
        using var console = new ConsoleCapture(input: "\n\ny\n\n");
        var existing = new Settings { ClientNumber = "123456789", DateOfBirth = "20/03/1997", Pin = "111111", RememberPin = true };

        var settings = Wizard.Run(existing);

        Assert.True(settings.RememberPin);
        Assert.Equal("111111", settings.Pin);
        Assert.Contains("press Enter to keep the current one", console.Error);
    }

    [Fact]
    public void A_pin_is_required_when_none_is_saved_yet()
    {
        using var console = new ConsoleCapture(input: "123456789\n20/03/1997\ny\n\n654321\n");

        var settings = Wizard.Run(new Settings());

        Assert.Equal("654321", settings.Pin);
    }

    [Fact]
    public void Closing_the_input_part_way_through_cancels()
    {
        using var console = new ConsoleCapture(input: "123456789\n");

        Assert.Throws<UserCancelledException>(() => Wizard.Run(new Settings()));
    }
}
