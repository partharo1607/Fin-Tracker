using System.Globalization;

namespace FinTracker.Api.Services;

/// <summary>Helpers for "yyyy-MM" month strings. A month is stored as the 1st of the month.</summary>
public static class Month
{
    public static DateOnly Current(TimeProvider? clock = null) => Of(Today(clock));

    /// <summary>Today in India Standard Time (falls back to local time).</summary>
    public static DateOnly Today(TimeProvider? clock = null)
    {
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"); // Windows id; also works on .NET 6+ Linux via ICU
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, tz).DateTime);
        }
        catch
        {
            return DateOnly.FromDateTime(now.LocalDateTime);
        }
    }

    public static DateOnly Of(DateOnly d) => new(d.Year, d.Month, 1);
    public static DateOnly Of(DateTime d) => new(d.Year, d.Month, 1);

    public static DateOnly Parse(string? value, DateOnly? fallback = null)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            DateOnly.TryParseExact(value.Trim() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;
        if (fallback.HasValue) return fallback.Value;
        throw new ArgumentException($"Invalid month '{value}'. Expected yyyy-MM.");
    }

    public static string Key(DateOnly m) => m.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static string Label(DateOnly m) => m.ToString("MMM yyyy", CultureInfo.InvariantCulture);
    public static DateOnly End(DateOnly m) => m.AddMonths(1).AddDays(-1);

    public static int MonthsBetween(DateOnly from, DateOnly to) =>
        (to.Year - from.Year) * 12 + to.Month - from.Month;
}
