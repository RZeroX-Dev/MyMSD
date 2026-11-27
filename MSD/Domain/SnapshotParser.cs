using MSD.Infrastructure;
using System.Text.Json.Nodes;

namespace MSD.Domain;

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
        if (Js.Prop(benefits, "benefits") is JsonArray benefitArray)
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
                    .Select(key => Js.Str(Js.Prop(item, key)))
                    .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))
                    ?? $"Benefit {index}";

                benefitList.Add(new BenefitInfo(
                    label,
                    Js.Dec(Js.Prop(item, "bankPaymentAmount")),
                    NzTime.Parse(Js.Str(Js.Prop(item, "nextPaymentDate")))));
            }
        }

        var appointmentList = new List<AppointmentInfo>();
        if (Js.Prop(appointments, "appointments") is JsonArray appointmentArray)
        {
            foreach (var item in appointmentArray)
            {
                if (item is null)
                {
                    continue;
                }

                var rawDate = Js.Str(Js.Prop(item, "date"));
                var location = Js.Prop(item, "location");
                var topic = Js.Str(Js.Prop(item, "topic"));
                var id = Js.Str(Js.Prop(item, "id")) ?? $"{rawDate}|{topic}";

                appointmentList.Add(new AppointmentInfo(
                    id,
                    NzTime.Parse(rawDate),
                    rawDate,
                    topic,
                    Js.Str(Js.Prop(item, "personMeeting")),
                    Js.Str(Js.Prop(location, "name")),
                    NzTime.Parse(Js.Str(Js.Prop(item, "endDate"))),
                    JoinAddress(Js.Prop(location, "address"))));
            }
        }

        var trafficLight = Js.Str(Js.Prop(client, "trafficLightStatus"));
        return new Snapshot(now, benefitList, appointmentList, trafficLight);
    }

    /// <summary>The service sends the address as a list of lines, e.g. ["Linwood","Christchurch"].</summary>
    private static string? JoinAddress(JsonNode? address)
    {
        if (address is JsonArray lines)
        {
            var parts = lines
                .Select(Js.Str)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line!.Trim())
                .ToList();
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }

        var single = Js.Str(address);
        return string.IsNullOrWhiteSpace(single) ? null : single.Trim();
    }
}