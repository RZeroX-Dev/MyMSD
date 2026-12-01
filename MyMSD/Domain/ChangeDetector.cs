namespace MyMSD.Domain;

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
        var previousBenefits = new Dictionary<string, BenefitInfo>();
        foreach (var benefit in previous.Benefits)
        {
            previousBenefits.TryAdd(benefit.Label, benefit);
        }

        var currentLabels = new HashSet<string>();
        foreach (var benefit in current.Benefits)
        {
            currentLabels.Add(benefit.Label);
            if (!previousBenefits.TryGetValue(benefit.Label, out var previousBenefit))
            {
                changes.Add(new Change(
                    "A new benefit is listed",
                    $"{benefit.Label}: new benefit ({Fmt.Money(benefit.Amount)}, next payment {Fmt.Day(benefit.NextPayment)})"));
                continue;
            }

            if (previousBenefit.NextPayment != benefit.NextPayment)
            {
                changes.Add(new Change(
                    "Next payment date updated",
                    $"{benefit.Label}: next payment is now {Fmt.Day(benefit.NextPayment)} (was {Fmt.Day(previousBenefit.NextPayment)})"));
            }

            if (previousBenefit.Amount != benefit.Amount)
            {
                changes.Add(new Change(
                    "Payment amount changed",
                    $"{benefit.Label}: amount is now {Fmt.Money(benefit.Amount)} (was {Fmt.Money(previousBenefit.Amount)})"));
            }
        }

        foreach (var removedBenefit in previousBenefits.Values)
        {
            if (!currentLabels.Contains(removedBenefit.Label))
            {
                changes.Add(new Change("A benefit is no longer listed", $"{removedBenefit.Label}: no longer listed"));
            }
        }

        // Appointments, matched by id.
        var previousAppointments = new Dictionary<string, AppointmentInfo>();
        foreach (var appointment in previous.Appointments)
        {
            previousAppointments.TryAdd(appointment.Id, appointment);
        }

        var currentIds = new HashSet<string>();
        foreach (var appointment in current.Appointments)
        {
            currentIds.Add(appointment.Id);
            if (!previousAppointments.TryGetValue(appointment.Id, out var previousAppointment))
            {
                changes.Add(new Change("A new appointment was added", $"New appointment: {Fmt.Appointment(appointment)}"));
                continue;
            }

            if (previousAppointment.Date != appointment.Date
                || previousAppointment.EndDate != appointment.EndDate
                || previousAppointment.Location != appointment.Location
                || previousAppointment.Address != appointment.Address
                || previousAppointment.With != appointment.With
                || previousAppointment.Topic != appointment.Topic)
            {
                changes.Add(new Change(
                    "An appointment changed",
                    $"Appointment changed: now {Fmt.Appointment(appointment)} (was {Fmt.Appointment(previousAppointment)})"));
            }
        }

        foreach (var removedAppointment in previousAppointments.Values)
        {
            if (currentIds.Contains(removedAppointment.Id))
            {
                continue;
            }

            // Appointments that have simply happened drop off the list; that is not news.
            if (removedAppointment.Date is { } scheduled && scheduled <= current.TakenAt)
            {
                continue;
            }

            changes.Add(new Change("An appointment was removed", $"Appointment no longer listed: {Fmt.Appointment(removedAppointment)}"));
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