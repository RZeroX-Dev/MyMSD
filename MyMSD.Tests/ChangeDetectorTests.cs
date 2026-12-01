using MyMSD.Domain;
using Xunit;

namespace MyMSD.Tests;

public class ChangeDetectorTests
{
    private static readonly DateTimeOffset Checked = new(2026, 1, 15, 0, 0, 0, TimeSpan.Zero);

    private static Snapshot Snap(
        BenefitInfo[]? benefits = null,
        AppointmentInfo[]? appointments = null,
        string? light = "GREEN") =>
        new(Checked, benefits ?? [], appointments ?? [], light);

    private static BenefitInfo Benefit(decimal amount = 100m, int payDay = 20) =>
        new("Example benefit", amount, new DateTimeOffset(2026, 1, payDay, 0, 0, 0, TimeSpan.FromHours(13)));

    private static AppointmentInfo Appointment(int day = 25, string location = "Example office") =>
        new("a1", new DateTimeOffset(2026, 1, day, 10, 0, 0, TimeSpan.FromHours(13)), null, "Example topic", "A Person", location);

    [Fact]
    public void First_run_is_a_baseline_and_reports_nothing()
    {
        var changes = ChangeDetector.Diff(null, Snap([Benefit()], [Appointment()]));

        Assert.Empty(changes);
    }

    [Fact]
    public void Identical_snapshots_report_nothing()
    {
        var before = Snap([Benefit()], [Appointment()]);
        var after = Snap([Benefit()], [Appointment()]);

        Assert.Empty(ChangeDetector.Diff(before, after));
    }

    [Fact]
    public void Next_payment_date_moving_is_reported()
    {
        var changes = ChangeDetector.Diff(Snap([Benefit(payDay: 20)]), Snap([Benefit(payDay: 27)]));

        var change = Assert.Single(changes);
        Assert.Equal("Next payment date updated", change.Summary);
        Assert.Contains("Example benefit", change.Detail);
    }

    [Fact]
    public void Amount_change_is_reported()
    {
        var changes = ChangeDetector.Diff(Snap([Benefit(amount: 100m)]), Snap([Benefit(amount: 120m)]));

        var change = Assert.Single(changes);
        Assert.Equal("Payment amount changed", change.Summary);
    }

    [Fact]
    public void New_appointment_is_reported()
    {
        var changes = ChangeDetector.Diff(Snap(), Snap(appointments: [Appointment()]));

        Assert.Equal("A new appointment was added", Assert.Single(changes).Summary);
    }

    [Fact]
    public void Rescheduled_appointment_is_reported()
    {
        var changes = ChangeDetector.Diff(
            Snap(appointments: [Appointment(day: 25)]),
            Snap(appointments: [Appointment(day: 28)]));

        Assert.Equal("An appointment changed", Assert.Single(changes).Summary);
    }

    [Fact]
    public void Appointment_that_has_passed_dropping_off_the_list_is_not_news()
    {
        var past = Appointment(day: 10); // before the 15th
        var changes = ChangeDetector.Diff(Snap(appointments: [past]), Snap());

        Assert.Empty(changes);
    }

    [Fact]
    public void Future_appointment_disappearing_is_reported()
    {
        var changes = ChangeDetector.Diff(Snap(appointments: [Appointment(day: 25)]), Snap());

        Assert.Equal("An appointment was removed", Assert.Single(changes).Summary);
    }

    [Fact]
    public void Traffic_light_change_is_reported()
    {
        var changes = ChangeDetector.Diff(Snap(light: "GREEN"), Snap(light: "AMBER"));

        Assert.Equal("Your traffic light status changed", Assert.Single(changes).Summary);
    }

    [Fact]
    public void Appointment_end_time_or_address_change_is_reported()
    {
        var start = new DateTimeOffset(2026, 1, 25, 10, 0, 0, TimeSpan.FromHours(13));
        var before = new AppointmentInfo("a1", start, null, "Topic", null, "Office", start.AddMinutes(30), "Linwood, Christchurch");
        var laterEnd = before with { EndDate = start.AddMinutes(60) };
        var newAddress = before with { Address = "Somewhere else" };

        Assert.Equal("An appointment changed", Assert.Single(ChangeDetector.Diff(Snap(appointments: [before]), Snap(appointments: [laterEnd]))).Summary);
        Assert.Equal("An appointment changed", Assert.Single(ChangeDetector.Diff(Snap(appointments: [before]), Snap(appointments: [newAddress]))).Summary);
    }

    [Fact]
    public void Summaries_never_contain_names_amounts_or_dates()
    {
        // The summaries are what the log file records.
        var changes = ChangeDetector.Diff(Snap([Benefit(amount: 100m)]), Snap([Benefit(amount: 123.45m, payDay: 27)]));

        Assert.NotEmpty(changes);
        Assert.All(changes, c =>
        {
            Assert.DoesNotContain("Example benefit", c.Summary, StringComparison.Ordinal);
            Assert.DoesNotContain("123", c.Summary, StringComparison.Ordinal);
        });
    }
}