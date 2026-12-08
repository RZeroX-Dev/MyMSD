using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MyMSD.Infrastructure;

internal static class JsonOptions
{
    /// <summary>Used for files we write and for --json output.</summary>
    public static readonly JsonSerializerOptions Pretty = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
}

/// <summary>Tolerant accessors for JSON whose exact shape we don't control.</summary>
internal static class SafeJson
{
    /// <summary>Returns a property of an object node, or null for anything else (never throws).</summary>
    public static JsonNode? Property(JsonNode? node, string key) =>
        node is JsonObject jsonObject && jsonObject.TryGetPropertyValue(key, out var value) ? value : null;

    /// <summary>String or number (or bool) rendered as text; null for objects, arrays and nulls.</summary>
    public static string? AsString(JsonNode? node) => node switch
    {
        null => null,
        JsonValue jsonValue when jsonValue.TryGetValue<string>(out var text) => text,
        JsonValue jsonValue => jsonValue.ToJsonString(),
        _ => null,
    };

    public static decimal? AsDecimal(JsonNode? node) =>
        decimal.TryParse(AsString(node), NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : null;

    public static JsonNode? TryParse(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}