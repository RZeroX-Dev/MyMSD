using MyMSD.Domain;
using Xunit;

namespace MyMSD.Tests;

public class NzTimeTests
{
    [Fact]
    public void Utc_timestamp_is_converted_to_new_zealand_time()
    {
        // January is daylight saving in NZ: UTC+13.
        var parsed = NzTime.Parse("2026-01-14T11:00:00Z");

        Assert.NotNull(parsed);
        Assert.Equal(new DateTime(2026, 1, 15, 0, 0, 0), parsed!.Value.DateTime);
        Assert.Equal(TimeSpan.FromHours(13), parsed.Value.Offset);
    }

    [Fact]
    public void Offset_in_the_text_is_respected()
    {
        var parsed = NzTime.Parse("2026-06-12T00:00:00+12:00");

        Assert.NotNull(parsed);
        Assert.Equal(new DateTime(2026, 6, 12, 0, 0, 0), parsed!.Value.DateTime);
    }

    [Fact]
    public void Date_without_an_offset_is_treated_as_new_zealand_local_time()
    {
        // June is standard time in NZ: UTC+12. A plain date must not be mistaken for "-12" offset.
        var parsed = NzTime.Parse("2026-06-12");

        Assert.NotNull(parsed);
        Assert.Equal(12, parsed!.Value.Day);
        Assert.Equal(TimeSpan.FromHours(12), parsed.Value.Offset);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a date")]
    public void Unparseable_input_gives_null(string? raw)
    {
        Assert.Null(NzTime.Parse(raw));
    }

    [Fact]
    public void Relative_uses_new_zealand_calendar_days()
    {
        // 01:00 UTC on 15 Jan is 14:00 on 15 Jan in NZ.
        var now = new DateTimeOffset(2026, 1, 15, 1, 0, 0, TimeSpan.Zero);

        Assert.Equal("Today", Fmt.Relative(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero), now)); // 23:00 NZ, 15th
        Assert.Equal("Tomorrow", Fmt.Relative(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero), now)); // 01:00 NZ, 16th
        Assert.Equal("In 3 days", Fmt.Relative(new DateTimeOffset(2026, 1, 18, 1, 0, 0, TimeSpan.Zero), now));
        Assert.Equal("2 days ago", Fmt.Relative(new DateTimeOffset(2026, 1, 13, 1, 0, 0, TimeSpan.Zero), now));
    }

    [Fact]
    public void Money_is_formatted_with_two_decimals()
    {
        Assert.Contains("1,234.50", Fmt.Money(1234.5m));
        Assert.Equal("N/A", Fmt.Money(null));
    }

    [Fact]
    public void Missing_values_show_as_na()
    {
        Assert.Equal("N/A", Fmt.Day(null));
        Assert.Equal("N/A", Fmt.Moment(null));
    }

    [Fact]
    public void Time_range_repeats_the_date_only_when_the_day_changes()
    {
        var start = new DateTimeOffset(2026, 12, 1, 11, 30, 0, TimeSpan.FromHours(13));

        var sameDay = Fmt.TimeRange(start, start.AddMinutes(30));
        var nextDay = Fmt.TimeRange(start, start.AddDays(1));

        Assert.StartsWith("Tue 1 Dec 2026, 11:30", sameDay, StringComparison.Ordinal);
        Assert.EndsWith("12:00 pm", sameDay, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Wed 2 Dec 2026", nextDay, StringComparison.Ordinal);
        Assert.Equal(Fmt.Moment(start), Fmt.TimeRange(start, null));
    }

    [Fact]
    public void Text_with_an_offset_but_no_real_date_gives_null()
    {
        Assert.Null(NzTime.Parse("2026-13-45T10:00:00+13:00"));
    }

    [Fact]
    public void Local_date_and_time_without_an_offset_gets_the_new_zealand_offset_for_that_date()
    {
        var summer = NzTime.Parse("2026-12-01 11:30");
        var winter = NzTime.Parse("2026-06-12 11:30");

        Assert.NotNull(summer);
        Assert.NotNull(winter);
        Assert.Equal(new DateTime(2026, 12, 1, 11, 30, 0), summer!.Value.DateTime);
        Assert.Equal(TimeSpan.FromHours(13), summer!.Value.Offset);
        Assert.Equal(TimeSpan.FromHours(12), winter!.Value.Offset);
    }

    [Fact]
    public void Relative_says_yesterday_for_the_previous_new_zealand_day()
    {
        // 01:00 UTC on 15 Jan is 14:00 on the 15th in NZ; 01:00 UTC on the 14th is 14:00 on the 14th.
        var now = new DateTimeOffset(2026, 1, 15, 1, 0, 0, TimeSpan.Zero);

        Assert.Equal("Yesterday", Fmt.Relative(new DateTimeOffset(2026, 1, 14, 1, 0, 0, TimeSpan.Zero), now));
    }

    [Fact]
    public void Time_range_ignores_an_end_that_is_not_after_the_start()
    {
        var start = new DateTimeOffset(2026, 12, 1, 11, 30, 0, TimeSpan.FromHours(13));

        Assert.Equal(Fmt.Moment(start), Fmt.TimeRange(start, start));
        Assert.Equal(Fmt.Moment(start), Fmt.TimeRange(start, start.AddMinutes(-5)));
        Assert.Equal("N/A", Fmt.TimeRange(null, start));
    }

    [Fact]
    public void Appointment_text_includes_the_person_and_place_when_they_are_known()
    {
        var when = new DateTimeOffset(2026, 12, 1, 11, 30, 0, TimeSpan.FromHours(13));
        var appointment = new AppointmentInfo("1", when, null, "Example topic", "A Person", "Example office");

        Assert.Equal(
            $"Example topic on {Fmt.Moment(when)} with A Person at Example office",
            Fmt.Appointment(appointment));
    }

    [Fact]
    public void Appointment_text_falls_back_to_defaults_for_missing_details()
    {
        var undated = new AppointmentInfo("1", null, null, null, "  ", "");
        var rawDateOnly = new AppointmentInfo("2", null, "soon", "Example topic", null, null);

        Assert.Equal("Appointment on N/A", Fmt.Appointment(undated));
        Assert.Equal("Example topic on soon", Fmt.Appointment(rawDateOnly));
    }
}