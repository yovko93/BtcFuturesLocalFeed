namespace BtcFuturesLocalFeed.Utils;

public static class TimeUtil
{
    public static DateTime FromUnixMs(long ms)
        => DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;

    public static double LatencyMs(DateTime exchangeTime, DateTime localTime)
        => (localTime - exchangeTime).TotalMilliseconds;
}