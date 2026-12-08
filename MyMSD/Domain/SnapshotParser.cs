using MyMSD.Infrastructure;
using System.Text.Json.Nodes;

namespace MyMSD.Domain;

/// <summary>
/// Turns the three raw API responses into a <see cref="Snapshot"/>. Parsing is deliberately
/// tolerant: a missing or oddly typed field gives null rather than an exception.
/// </summary>
internal static class SnapshotParser
{
    // Which field holds a benefit's name is a best guess. The first non-empty one wins; otherwise the benefit is labelled "Benefit 1", "Benefit 2", ...
    private static readonly string[] BenefitLabelKeys =
        ["benefitName", "name", "benefitType", "type", "description", "displayName", "title"];

    public static Snapshot Parse(JsonNode? client, JsonNode? appointments, JsonNode? benefits, DateTimeOffset now)
    {
        var benefitList = new List<BenefitInfo>();
        if (SafeJson.Property(benefits, "benefits") is JsonArray benefitArray)
        {
            var index = 0;
            foreach (var item in benefitArray)
            {
                index++;
                if (item is null)
                {
                    continue;
                }

                var label = BenefitLabelKeys
                    .Select(key => SafeJson.AsString(SafeJson.Property(item, key)))
                    .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate))
                    ?? $"Benefit {index}";

                benefitList.Add(new BenefitInfo(
                    label,
                    SafeJson.AsDecimal(SafeJson.Property(item, "bankPaymentAmount")),
                    NzTime.Parse(SafeJson.AsString(SafeJson.Property(item, "nextPaymentDate")))));
            }
        }

        var appointmentList = new List<AppointmentInfo>();
        if (SafeJson.Property(appointments, "appointments") is JsonArray appointmentArray)
        {
            foreach (var item in appointmentArray)
            {
                if (item is null)
                {
                    continue;
                }

                var rawDate = SafeJson.AsString(SafeJson.Property(item, "date"));
                var location = SafeJson.Property(item, "location");
                var topic = SafeJson.AsString(SafeJson.Property(item, "topic"));
                var id = SafeJson.AsString(SafeJson.Property(item, "id")) ?? $"{rawDate}|{topic}";

                appointmentList.Add(new AppointmentInfo(
                    id,
                    NzTime.Parse(rawDate),
                    rawDate,
                    topic,
                    SafeJson.AsString(SafeJson.Property(item, "personMeeting")),
                    SafeJson.AsString(SafeJson.Property(location, "name")),
                    NzTime.Parse(SafeJson.AsString(SafeJson.Property(item, "endDate"))),
                    JoinAddress(SafeJson.Property(location, "address"))));
            }
        }

        var trafficLight = SafeJson.AsString(SafeJson.Property(client, "trafficLightStatus"));
        return new Snapshot(now, benefitList, appointmentList, trafficLight);
    }

    /// <summary>The service sends the address as a list of lines, e.g. ["Linwood","Christchurch"].</summary>
    private static string? JoinAddress(JsonNode? address)
    {
        if (address is JsonArray lines)
        {
            var parts = lines
                .Select(SafeJson.AsString)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line!.Trim())
                .ToList();
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }

        var single = SafeJson.AsString(address);
        return string.IsNullOrWhiteSpace(single) ? null : single.Trim();
    }
}