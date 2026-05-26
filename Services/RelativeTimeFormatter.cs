namespace CodexTrayWidget.Services;

public static class RelativeTimeFormatter
{
    public static string FormatResetText(DateTimeOffset? resetsAt)
    {
        if (!resetsAt.HasValue)
        {
            return "Reset unavailable";
        }

        var now = DateTimeOffset.Now;
        var remaining = resetsAt.Value - now;
        if (remaining <= TimeSpan.Zero)
        {
            return "Resets soon";
        }

        if (remaining.TotalDays >= 1)
        {
            var days = (int)Math.Floor(remaining.TotalDays);
            var hours = remaining.Hours;
            return hours > 0
                ? $"Resets in {days}d {hours}h"
                : $"Resets in {days}d";
        }

        if (remaining.TotalHours >= 1)
        {
            return $"Resets in {(int)Math.Floor(remaining.TotalHours)}h {remaining.Minutes}m";
        }

        if (remaining.TotalMinutes >= 1)
        {
            return $"Resets in {Math.Max(1, remaining.Minutes)}m";
        }

        return "Resets in under 1m";
    }
}
