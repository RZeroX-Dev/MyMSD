using MSD.Domain;

namespace MSD.Cli;

/// <summary>The human-readable report: boxed panels with colour, written to stdout.</summary>
internal static class ConsoleReport
{
    private const int LabelWidth = 14;

    public static void Print(Snapshot snapshot, IReadOnlyList<Change> changes)
    {
        var t = Theme.Out;
        var now = snapshot.TakenAt;

        t.WriteLine();
        t.Panel(
            null,
            ConsoleColor.Cyan,
            [
                [new Seg("MSD", ConsoleColor.Cyan), new Seg($"  {t.Sep}  "), new Seg("My MSD summary")],
                [new Seg($"Checked {Fmt.Moment(now)}")],
            ]);

        if (changes.Count > 0)
        {
            t.WriteLine();
            PrintChanges(changes);
        }

        t.WriteLine();
        t.Panel("Benefits", ConsoleColor.Cyan, BenefitLines(t, snapshot, now));

        t.WriteLine();
        t.Panel("Appointments", ConsoleColor.Cyan, AppointmentLines(t, snapshot, now));

        t.WriteLine();
        if (snapshot.TrafficLight is null)
        {
            t.WriteLine(new Seg("No traffic light status found."));
        }
        else
        {
            var colour = ColourFor(snapshot.TrafficLight);
            t.WriteLine(
                new Seg(t.Dot + " ", colour),
                new Seg("Traffic light  "),
                new Seg(snapshot.TrafficLight, colour));
        }

        t.WriteLine();
    }

    public static void PrintChanges(IReadOnlyList<Change> changes)
    {
        var t = Theme.Out;
        var lines = new List<Seg[]>();
        var wrapWidth = t.Width - 4 - 2;

        foreach (var change in changes)
        {
            var first = true;
            foreach (var text in Theme.Wrap(change.Detail, wrapWidth))
            {
                lines.Add(
                [
                    first ? new Seg(t.Warn + " ", ConsoleColor.Yellow) : new Seg("  "),
                    new Seg(text),
                ]);
                first = false;
            }
        }

        t.Panel("What changed", ConsoleColor.Yellow, lines);
    }

    private static List<Seg[]> BenefitLines(Theme t, Snapshot snapshot, DateTimeOffset now)
    {
        var lines = new List<Seg[]>();
        if (snapshot.Benefits.Count == 0)
        {
            lines.Add([new Seg("No benefits found.")]);
            return lines;
        }

        foreach (var b in snapshot.Benefits)
        {
            if (lines.Count > 0)
            {
                lines.Add([]);
            }

            lines.Add([new Seg(b.Label, ConsoleColor.Cyan)]);
            lines.Add(Row("Amount", b.Amount is null ? new Seg("N/A") : new Seg(Fmt.Money(b.Amount), ConsoleColor.Green)));

            if (b.NextPayment is { } d)
            {
                var relative = Fmt.Relative(d, now);
                lines.Add(Row(
                    "Next payment",
                    new Seg(Fmt.Day(d)),
                    new Seg($" {t.Sep} "),
                    new Seg(relative, RelativeColour(relative, ConsoleColor.Green))));
            }
            else
            {
                lines.Add(Row("Next payment", new Seg("N/A")));
            }
        }

        return lines;
    }

    private static List<Seg[]> AppointmentLines(Theme t, Snapshot snapshot, DateTimeOffset now)
    {
        var lines = new List<Seg[]>();
        if (snapshot.Appointments.Count == 0)
        {
            lines.Add([new Seg("No appointments found.")]);
            return lines;
        }

        foreach (var a in snapshot.Appointments)
        {
            if (lines.Count > 0)
            {
                lines.Add([]);
            }

            lines.Add([new Seg(a.Topic ?? "Appointment", ConsoleColor.Cyan)]);

            if (a.Date is { } d)
            {
                var relative = Fmt.Relative(d, now);
                lines.Add(Row(
                    "When",
                    new Seg(Fmt.TimeRange(d, a.EndDate)),
                    new Seg($" {t.Sep} "),
                    new Seg(relative, RelativeColour(relative, ConsoleColor.Yellow))));
            }
            else
            {
                lines.Add(Row("When", new Seg(a.RawDate ?? "N/A")));
            }

            lines.Add(Row("With", Value(a.With)));
            lines.Add(Row("Where", Value(a.Location)));
            lines.Add(Row("Address", Value(a.Address)));
            lines.Add(Row("ID", new Seg(a.Id)));
        }

        return lines;
    }

    private static Seg Value(string? text) =>
        string.IsNullOrWhiteSpace(text) ? new Seg("N/A") : new Seg(text);

    private static Seg[] Row(string label, params Seg[] value) =>
        [new Seg("  " + label.PadRight(LabelWidth)), .. value];

    /// <summary>"Today" or "Tomorrow" is highlighted; everything else uses the normal colour.</summary>
    private static ConsoleColor? RelativeColour(string relative, ConsoleColor highlight) =>
        (relative is "Today" or "Tomorrow") ? highlight : null;

    private static ConsoleColor? ColourFor(string status)
    {
        var s = status.ToLowerInvariant();
        if (s.Contains("green", StringComparison.Ordinal))
        {
            return ConsoleColor.Green;
        }

        if (s.Contains("red", StringComparison.Ordinal))
        {
            return ConsoleColor.Red;
        }

        if (s.Contains("amber", StringComparison.Ordinal)
            || s.Contains("orange", StringComparison.Ordinal)
            || s.Contains("yellow", StringComparison.Ordinal))
        {
            return ConsoleColor.Yellow;
        }

        return null;
    }
}