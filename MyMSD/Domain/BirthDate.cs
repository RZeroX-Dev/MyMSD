using System.Globalization;

namespace MyMSD.Domain;

/// <summary>
/// You type your date of birth the New Zealand way (day/month/year, e.g. 20/03/1997); MyMSD's login
/// wants it as yyyy-MM-dd (1997-03-20). Slash, dash and dot formats are always read day-first, so
/// 03/04/1997 is 3 April.
/// </summary>
internal static class BirthDate
{
    private static readonly string[] Formats =
    [
        "yyyy-M-d",     // 1997-03-20 (already the login format)
        "d/M/yyyy",     // 20/03/1997
        "d-M-yyyy",     // 20-03-1997
        "d.M.yyyy",     // 20.03.1997
        "d MMM yyyy",   // 20 Mar 1997
        "d MMMM yyyy",  // 20 March 1997
    ];

    /// <summary>Converts what was typed to yyyy-MM-dd. False if it isn't a real, past date.</summary>
    public static bool TryNormalize(string? input, out string iso) =>
        TryNormalize(input, DateTime.Today, out iso);

    internal static bool TryNormalize(string? input, DateTime today, out string iso)
    {
        iso = "";
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        if (!DateTime.TryParseExact(
                input.Trim(), Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return false;
        }

        if (date.Year < 1900 || date.Date > today.Date)
        {
            return false;
        }

        iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return true;
    }
}