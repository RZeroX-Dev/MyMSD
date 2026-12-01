using MyMSD.Domain;

namespace MyMSD.Cli;

/// <summary>The human-readable report: boxed panels with colour, written to stdout.</summary>
internal static class ConsoleReport
{
    private const int LabelWidth = 14;

    public static void Print(Snapshot snapshot, IReadOnlyList<Change> changes)
    {
        var theme = Theme.Out;
        var now = snapshot.TakenAt;

        theme.WriteLine();
        theme.Panel(
            null,
            ConsoleColor.Cyan,
            [
                [new Seg("MyMSD", ConsoleColor.Cyan), new Seg($"  {theme.Sep}  "), new Seg("MyMSD summary")],
                [new Seg($"Checked {Fmt.Moment(now)}")],
            ]);

        if (changes.Count > 0)
        {
            theme.WriteLine();
            PrintChanges(changes);
        }

        theme.WriteLine();
        theme.Panel("Benefits", ConsoleColor.Cyan, BenefitLines(theme, snapshot, now));

        theme.WriteLine();
        theme.Panel("Appointments", ConsoleColor.Cyan, AppointmentLines(theme, snapshot, now));

        theme.WriteLine();
        if (snapshot.TrafficLight is null)
        {
            theme.WriteLine(new Seg("No traffic light status found."));
        }
        else
        {
            var colour = ColourFor(snapshot.TrafficLight);
            theme.WriteLine(
                new Seg($"{theme.Dot} ", colour),
                new Seg("Traffic light  "),
                new Seg(snapshot.TrafficLight, colour));
        }

        theme.WriteLine();
    }

    public static void PrintChanges(IReadOnlyList<Change> changes)
    {
        var theme = Theme.Out;
        var lines = new List<Seg[]>();
        var wrapWidth = theme.Width - 4 - 2;

        foreach (var change in changes)
        {
            var first = true;
            foreach (var text in Theme.Wrap(change.Detail, wrapWidth))
            {
                lines.Add(
                [
                    first ? new Seg($"{theme.Warn} ", ConsoleColor.Yellow) : new Seg("  "),
                    new Seg(text),
                ]);
                first = false;
            }
        }

        theme.Panel("What changed", ConsoleColor.Yellow, lines);
    }

    private static List<Seg[]> BenefitLines(Theme theme, Snapshot snapshot, DateTimeOffset now)
    {
        var lines = new List<Seg[]>();
        if (snapshot.Benefits.Count == 0)
        {
            lines.Add([new Seg("No benefits found.")]);
            return lines;
        }

        foreach (var benefit in snapshot.Benefits)
        {
            if (lines.Count > 0)
            {
                lines.Add([]);
            }

            lines.Add([new Seg(benefit.Label, ConsoleColor.Cyan)]);
            lines.Add(Row("Amount", benefit.Amount is null ? new Seg("N/A") : new Seg(Fmt.Money(benefit.Amount), ConsoleColor.Green)));

            if (benefit.NextPayment is { } nextPayment)
            {
                var relative = Fmt.Relative(nextPayment, now);
                lines.Add(Row(
                    "Next payment",
                    new Seg(Fmt.Day(nextPayment)),
                    new Seg($" {theme.Sep} "),
                    new Seg(relative, RelativeColour(relative, ConsoleColor.Green))));
            }
            else
            {
                lines.Add(Row("Next payment", new Seg("N/A")));
            }
        }

        return lines;
    }

    private static List<Seg[]> AppointmentLines(Theme theme, Snapshot snapshot, DateTimeOffset now)
    {
        var lines = new List<Seg[]>();
        if (snapshot.Appointments.Count == 0)
        {
            lines.Add([new Seg("No appointments found.")]);
            return lines;
        }

        foreach (var appointment in snapshot.Appointments)
        {
            if (lines.Count > 0)
            {
                lines.Add([]);
            }

            lines.Add([new Seg(appointment.Topic ?? "Appointment", ConsoleColor.Cyan)]);

            if (appointment.Date is { } start)
            {
                var relative = Fmt.Relative(start, now);
                lines.Add(Row(
                    "When",
                    new Seg(Fmt.TimeRange(start, appointment.EndDate)),
                    new Seg($" {theme.Sep} "),
                    new Seg(relative, RelativeColour(relative, ConsoleColor.Yellow))));
            }
            else
            {
                lines.Add(Row("When", new Seg(appointment.RawDate ?? "N/A")));
            }

            lines.Add(Row("With", Value(appointment.With)));
            lines.Add(Row("Where", Value(appointment.Location)));
            lines.Add(Row("Address", Value(appointment.Address)));
            lines.Add(Row("ID", new Seg(appointment.Id)));
        }

        return lines;
    }

    private static Seg Value(string? text) =>
        string.IsNullOrWhiteSpace(text) ? new Seg("N/A") : new Seg(text);

    private static Seg[] Row(string label, params Seg[] value) =>
        [new Seg($"  {label.PadRight(LabelWidth)}"), .. value];

    /// <summary>"Today" or "Tomorrow" is highlighted; everything else uses the normal colour.</summary>
    private static ConsoleColor? RelativeColour(string relative, ConsoleColor highlight) =>
        (relative is "Today" or "Tomorrow") ? highlight : null;

    private static ConsoleColor? ColourFor(string status)
    {
        var lowered = status.ToLowerInvariant();
        if (lowered.Contains("green", StringComparison.Ordinal))
        {
            return ConsoleColor.Green;
        }

        if (lowered.Contains("red", StringComparison.Ordinal))
        {
            return ConsoleColor.Red;
        }

        if (lowered.Contains("amber", StringComparison.Ordinal)
            || lowered.Contains("orange", StringComparison.Ordinal)
            || lowered.Contains("yellow", StringComparison.Ordinal))
        {
            return ConsoleColor.Yellow;
        }

        return null;
    }
}