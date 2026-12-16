using HRSystem.Domain;

namespace HRSystem.Components;

public static class Fmt
{
    public static string Date(DateOnly d) => d.ToString("d MMM yyyy");

    public static string Short(DateOnly d) => d.ToString("d MMM");

    public static string Range(DateOnly start, DateOnly end)
    {
        if (start == end) return start.ToString("ddd d MMM");
        if (start.Year != end.Year) return $"{start:d MMM yyyy} – {end:d MMM yyyy}";
        if (start.Month == end.Month) return $"{start.Day}–{end:d MMM}";
        return $"{start:d MMM} – {end:d MMM}";
    }

    public static string Tenure(DateOnly hired, DateOnly asOf)
    {
        var months = (asOf.Year - hired.Year) * 12 + asOf.Month - hired.Month - (asOf.Day < hired.Day ? 1 : 0);
        if (months < 1)
        {
            var days = asOf.DayNumber - hired.DayNumber;
            return days <= 0 ? "Starts soon" : $"{days} day{(days == 1 ? "" : "s")}";
        }
        var years = months / 12;
        var rem = months % 12;
        if (years == 0) return $"{rem} mo";
        return rem == 0 ? $"{years} yr" : $"{years} yr {rem} mo";
    }

    public static string Money(int amount) => $"${amount:N0}";

    public static string Days(int days) => $"{days} day{(days == 1 ? "" : "s")}";

    public static string Ago(DateTime when, DateTime now)
    {
        var span = now - when;
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes}m ago";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h ago";
        if (span.TotalDays < 7) return $"{(int)span.TotalDays}d ago";
        return when.ToString("d MMM");
    }

    /// <summary>Stable 0–6 bucket so a person keeps the same avatar colour everywhere.</summary>
    public static int Tone(string seed)
    {
        unchecked
        {
            var hash = 17;
            foreach (var c in seed) hash = hash * 31 + c;
            return Math.Abs(hash % 7);
        }
    }
}
