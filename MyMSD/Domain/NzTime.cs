using System.Globalization;
using System.Text.RegularExpressions;

namespace MyMSD.Domain;

/// <summary>
/// All dates are shown in New Zealand time and formatted for en-NZ, whatever the machine's own
/// time zone or culture is.
/// </summary>
internal static partial class NzTime
{
    public static CultureInfo Culture { get; } = FindCulture();
    public static TimeZoneInfo Zone { get; } = FindZone();

    // A trailing "Z" or +hh:mm / +hhmm. Requires a ':' elsewhere in the string so a plain date
    // like 2026-06-12 is not mistaken for an offset.
    [GeneratedRegex(@"(Z|[+-]\d{2}:?\d{2})$", RegexOptions.IgnoreCase)]
    private static partial Regex OffsetSuffix();

    public static DateTimeOffset? Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        raw = raw.Trim();

        if (raw.Contains(':') && OffsetSuffix().IsMatch(raw))
        {
            return DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var withOffset)
                ? TimeZoneInfo.ConvertTime(withOffset, Zone)
                : null;
        }

        // No offset in the text: treat it as New Zealand local time.
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
            return new DateTimeOffset(unspecified, Zone.GetUtcOffset(unspecified));
        }

        return null;
    }

    public static DateTimeOffset ToNz(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Zone);

    private static TimeZoneInfo FindZone()
    {
        foreach (var zoneId in new[] { "Pacific/Auckland", "New Zealand Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(zoneId);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.Utc;
    }

    private static CultureInfo FindCulture()
    {
        try
        {
            return CultureInfo.GetCultureInfo("en-NZ");
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}