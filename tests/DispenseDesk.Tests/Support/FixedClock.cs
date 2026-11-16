namespace DispenseDesk.Tests.Support;

/// <summary>A clock frozen at a chosen instant, in a fixed UTC+10 "Brisbane" zone, independent of the machine running the tests.</summary>
public sealed class FixedClock(DateTimeOffset utcNow) : TimeProvider
{
    public static readonly TimeZoneInfo Brisbane =
        TimeZoneInfo.CreateCustomTimeZone("Test/Brisbane", TimeSpan.FromHours(10), "Brisbane", "AEST");

    public DateTimeOffset UtcNow { get; set; } = utcNow;

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public override TimeZoneInfo LocalTimeZone => Brisbane;

    public static FixedClock AtBrisbane(int year, int month, int day, int hour = 12, int minute = 0) =>
        new(new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(10)).ToUniversalTime());

    /// <summary>The date every integration test treats as "today": Tuesday 17 November 2026, midday.</summary>
    public static FixedClock Default() => AtBrisbane(2026, 11, 17);
}
