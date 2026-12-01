using System.Text;

namespace MyMSD.Domain;

/// <summary>Display formatting (New Zealand time, en-NZ culture).</summary>
internal static class Fmt
{
    public static string Money(decimal? value) =>
        value is { } amount ? amount.ToString("C", NzTime.Culture) : "N/A";

    public static string Day(DateTimeOffset? value) =>
        value is { } date ? NzTime.ToNz(date).ToString("ddd d MMM yyyy", NzTime.Culture) : "N/A";

    public static string Moment(DateTimeOffset? value) =>
        value is { } date ? NzTime.ToNz(date).ToString("ddd d MMM yyyy, h:mm tt", NzTime.Culture) : "N/A";

    /// <summary>
    /// "Tue 1 Dec 2026, 11:30 am" or, when an end time is known, "Tue 1 Dec 2026, 11:30 am - 12:00 pm"
    /// (the end repeats the date only if it falls on a different New Zealand day).
    /// </summary>
    public static string TimeRange(DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start is not { } startTime || end is not { } endTime || endTime <= startTime)
        {
            return Moment(start);
        }

        var sameDay = NzTime.ToNz(startTime).Date == NzTime.ToNz(endTime).Date;
        var endText = sameDay ? NzTime.ToNz(endTime).ToString("h:mm tt", NzTime.Culture) : Moment(endTime);
        return $"{Moment(startTime)} - {endText}";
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

    public static string Appointment(AppointmentInfo appointment)
    {
        var topic = appointment.Topic ?? "Appointment";
        var dateText = appointment.Date is null ? (appointment.RawDate ?? "N/A") : Moment(appointment.Date);

        var text = new StringBuilder($"{topic} on {dateText}");
        if (!string.IsNullOrWhiteSpace(appointment.With))
        {
            text.Append($" with {appointment.With}");
        }

        if (!string.IsNullOrWhiteSpace(appointment.Location))
        {
            text.Append($" at {appointment.Location}");
        }

        return text.ToString();
    }
}