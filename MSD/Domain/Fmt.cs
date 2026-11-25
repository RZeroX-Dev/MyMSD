using System.Text;

namespace MSD.Domain;

/// <summary>Display formatting (New Zealand time, en-NZ culture).</summary>
internal static class Fmt
{
    public static string Money(decimal? value) =>
        value is { } d ? d.ToString("C", NzTime.Culture) : "N/A";

    public static string Day(DateTimeOffset? value) =>
        value is { } d ? NzTime.ToNz(d).ToString("ddd d MMM yyyy", NzTime.Culture) : "N/A";

    public static string Moment(DateTimeOffset? value) =>
        value is { } d ? NzTime.ToNz(d).ToString("ddd d MMM yyyy, h:mm tt", NzTime.Culture) : "N/A";

    /// <summary>
    /// "Tue 1 Dec 2026, 11:30 am" or, when an end time is known, "Tue 1 Dec 2026, 11:30 am - 12:00 pm"
    /// (the end repeats the date only if it falls on a different New Zealand day).
    /// </summary>
    public static string TimeRange(DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start is not { } s || end is not { } e || e <= s)
        {
            return Moment(start);
        }

        var sameDay = NzTime.ToNz(s).Date == NzTime.ToNz(e).Date;
        var endText = sameDay ? NzTime.ToNz(e).ToString("h:mm tt", NzTime.Culture) : Moment(e);
        return $"{Moment(s)} - {endText}";
    }

    /// <summary>"Today", "Tomorrow", "In 3 days", "2 days ago" - by New Zealand calendar day.</summary>
    public static string Relative(DateTimeOffset target, DateTimeOffset now)
    {
        var days = (NzTime.ToNz(target).Date - NzTime.ToNz(now).Date).Days;
        return days switch
        {
            0 => "Today",
            1 => "Tomorrow",
            -1 => "Yesterday",
            > 1 => $"In {days} days",
            _ => $"{-days} days ago",
        };
    }

    public static string Appointment(AppointmentInfo a)
    {
        var sb = new StringBuilder(a.Topic ?? "Appointment");
        sb.Append(" on ").Append(a.Date is null ? (a.RawDate ?? "N/A") : Moment(a.Date));
        if (!string.IsNullOrWhiteSpace(a.With))
        {
            sb.Append(" with ").Append(a.With);
        }

        if (!string.IsNullOrWhiteSpace(a.Location))
        {
            sb.Append(" at ").Append(a.Location);
        }

        return sb.ToString();
    }
}