namespace MSD.Domain;

internal static class ChangeDetector
{
    /// <summary>
    /// Compares two snapshots. The first run (no previous snapshot) is only a baseline and reports nothing.
    /// Note: a recurring benefit's "next payment date" naturally moves forward after each payment,
    /// so that is reported as an update rather than a problem.
    /// </summary>
    public static IReadOnlyList<Change> Diff(Snapshot? previous, Snapshot current)
    {
        var changes = new List<Change>();
        if (previous is null)
        {
            return changes;
        }

        // Benefits, matched by label.
        var oldBenefits = new Dictionary<string, BenefitInfo>();
        foreach (var b in previous.Benefits)
        {
            oldBenefits.TryAdd(b.Label, b);
        }

        var currentLabels = new HashSet<string>();
        foreach (var b in current.Benefits)
        {
            currentLabels.Add(b.Label);
            if (!oldBenefits.TryGetValue(b.Label, out var before))
            {
                changes.Add(new Change(
                    "A new benefit is listed",
                    $"{b.Label}: new benefit ({Fmt.Money(b.Amount)}, next payment {Fmt.Day(b.NextPayment)})"));
                continue;
            }

            if (before.NextPayment != b.NextPayment)
            {
                changes.Add(new Change(
                    "Next payment date updated",
                    $"{b.Label}: next payment is now {Fmt.Day(b.NextPayment)} (was {Fmt.Day(before.NextPayment)})"));
            }

            if (before.Amount != b.Amount)
            {
                changes.Add(new Change(
                    "Payment amount changed",
                    $"{b.Label}: amount is now {Fmt.Money(b.Amount)} (was {Fmt.Money(before.Amount)})"));
            }
        }

        foreach (var removed in oldBenefits.Values)
        {
            if (!currentLabels.Contains(removed.Label))
            {
                changes.Add(new Change("A benefit is no longer listed", $"{removed.Label}: no longer listed"));
            }
        }

        // Appointments, matched by id.
        var oldAppointments = new Dictionary<string, AppointmentInfo>();
        foreach (var a in previous.Appointments)
        {
            oldAppointments.TryAdd(a.Id, a);
        }

        var currentIds = new HashSet<string>();
        foreach (var a in current.Appointments)
        {
            currentIds.Add(a.Id);
            if (!oldAppointments.TryGetValue(a.Id, out var before))
            {
                changes.Add(new Change("A new appointment was added", $"New appointment: {Fmt.Appointment(a)}"));
                continue;
            }

            if (before.Date != a.Date || before.EndDate != a.EndDate || before.Location != a.Location
                || before.Address != a.Address || before.With != a.With || before.Topic != a.Topic)
            {
                changes.Add(new Change(
                    "An appointment changed",
                    $"Appointment changed: now {Fmt.Appointment(a)} (was {Fmt.Appointment(before)})"));
            }
        }

        foreach (var gone in oldAppointments.Values)
        {
            if (currentIds.Contains(gone.Id))
            {
                continue;
            }

            // Appointments that have simply happened drop off the list; that is not news.
            if (gone.Date is { } scheduled && scheduled <= current.TakenAt)
            {
                continue;
            }

            changes.Add(new Change("An appointment was removed", $"Appointment no longer listed: {Fmt.Appointment(gone)}"));
        }

        if (!string.Equals(previous.TrafficLight, current.TrafficLight, StringComparison.OrdinalIgnoreCase))
        {
            changes.Add(new Change(
                "Your traffic light status changed",
                $"Traffic light status: {current.TrafficLight ?? "N/A"} (was {previous.TrafficLight ?? "N/A"})"));
        }

        return changes;
    }
}