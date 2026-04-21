using UnityEngine;

public static class UiTimeFormatUtility
{
    public static string FormatCountdown(long totalSeconds)
    {
        long seconds = System.Math.Max(0L, totalSeconds);
        long hours = seconds / 3600;
        long minutes = (seconds % 3600) / 60;
        long secs = seconds % 60;

        if (hours > 0)
            return string.Format("{0}:{1:00}:{2:00}", hours, minutes, secs);

        return string.Format("{0:00}:{1:00}", minutes, secs);
    }

    public static string FormatCountdown(int totalSeconds)
    {
        return FormatCountdown((long)Mathf.Max(0, totalSeconds));
    }
}
