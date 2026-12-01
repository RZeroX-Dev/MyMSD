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
}