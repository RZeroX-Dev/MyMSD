using MyMSD.Cli;
using MyMSD.Domain;
using Xunit;

namespace MyMSD.Tests;

/// <summary>
/// The report writes through <see cref="Theme.Out"/>, which uses the process-wide console, so the
/// output is captured with Console.SetOut. This is the only test class that does that.
/// </summary>
[Collection("Console")]
public sealed class ConsoleReportTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);

    private readonly TextWriter _originalOut = Console.Out;
    private readonly StringWriter _captured = new();

    public ConsoleReportTests() => Console.SetOut(_captured);

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        _captured.Dispose();
    }

    private string Output => _captured.ToString();

    [Fact]
    public void Report_with_no_data_says_so_and_has_no_changes_box()
    {
        ConsoleReport.Print(new Snapshot(Now, [], [], null), []);

        Assert.Contains("No benefits found.", Output, StringComparison.Ordinal);
        Assert.Contains("No appointments found.", Output, StringComparison.Ordinal);
        Assert.Contains("No traffic light status found.", Output, StringComparison.Ordinal);
        Assert.DoesNotContain("What changed", Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_shows_each_benefit_with_its_amount_and_next_payment()
    {
        var nextPayment = new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.FromHours(13));
        var benefits = new[]
        {
            new BenefitInfo("Example benefit", 123.45m, nextPayment),
            new BenefitInfo("Other benefit", null, null),
        };

        ConsoleReport.Print(new Snapshot(Now, benefits, [], "GREEN"), []);

        Assert.Contains("Example benefit", Output, StringComparison.Ordinal);
        Assert.Contains(Fmt.Money(123.45m), Output, StringComparison.Ordinal);
        Assert.Contains(Fmt.Day(nextPayment), Output, StringComparison.Ordinal);
        Assert.Contains(Fmt.Relative(nextPayment, Now), Output, StringComparison.Ordinal);
        Assert.Contains("Other benefit", Output, StringComparison.Ordinal);
        Assert.Contains("N/A", Output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_payment_due_later_the_same_day_is_labelled_today()
    {
        var benefits = new[] { new BenefitInfo("Example benefit", 10m, Now.AddHours(1)) };

        ConsoleReport.Print(new Snapshot(Now, benefits, [], null), []);

        Assert.Contains("Today", Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_shows_appointment_details_and_fills_in_what_is_missing()
    {
        var appointments = new[]
        {
            new AppointmentInfo("123", null, "soon", "Example topic", null, "Example office"),
            new AppointmentInfo("456", null, null, null, "A Person", null, null, "1 Example Street"),
        };

        ConsoleReport.Print(new Snapshot(Now, [], appointments, null), []);

        Assert.Contains("Example topic", Output, StringComparison.Ordinal);
        Assert.Contains("soon", Output, StringComparison.Ordinal);
        Assert.Contains("Example office", Output, StringComparison.Ordinal);
        Assert.Contains("123", Output, StringComparison.Ordinal);
        Assert.Contains("A Person", Output, StringComparison.Ordinal);
        Assert.Contains("1 Example Street", Output, StringComparison.Ordinal);
        Assert.Contains("456", Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_lists_the_changes_in_their_own_box()
    {
        var changes = new[] { new Change("Payment amount changed", "Example benefit: amount is now $10.00 (was $5.00)") };

        ConsoleReport.Print(new Snapshot(Now, [], [], null), changes);

        Assert.Contains("What changed", Output, StringComparison.Ordinal);
        Assert.Contains("Example benefit: amount is now $10.00 (was $5.00)", Output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_long_change_wraps_and_the_box_stays_rectangular()
    {
        var detail = string.Join(' ', Enumerable.Repeat("word", 60));

        ConsoleReport.PrintChanges([new Change("Example", detail)]);

        var lines = Output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Length > 3, "the change should wrap onto several lines");
        Assert.All(lines, line => Assert.Equal(lines[0].Length, line.Length));
    }

    [Theory]
    [InlineData("GREEN")]
    [InlineData("Red")]
    [InlineData("amber")]
    [InlineData("Orange")]
    [InlineData("yellow")]
    [InlineData("something else")]
    public void Traffic_light_status_is_shown_whatever_its_colour(string status)
    {
        ConsoleReport.Print(new Snapshot(Now, [], [], status), []);

        Assert.Contains($"Traffic light  {status}", Output, StringComparison.Ordinal);
    }
}
