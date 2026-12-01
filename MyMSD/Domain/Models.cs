namespace MyMSD.Domain;

internal sealed record BenefitInfo(string Label, decimal? Amount, DateTimeOffset? NextPayment);

internal sealed record AppointmentInfo(
    string Id,
    DateTimeOffset? Date,
    string? RawDate,
    string? Topic,
    string? With,
    string? Location,
    DateTimeOffset? EndDate = null,
    string? Address = null);

internal sealed record Snapshot(
    DateTimeOffset TakenAt,
    IReadOnlyList<BenefitInfo> Benefits,
    IReadOnlyList<AppointmentInfo> Appointments,
    string? TrafficLight);

/// <summary>One difference between the previous snapshot and the current one.</summary>
/// <param name="Summary">Short generic wording, with no names, amounts or dates (this is what the log file records).</param>
/// <param name="Detail">Full wording with names, amounts and dates.</param>
internal sealed record Change(string Summary, string Detail);