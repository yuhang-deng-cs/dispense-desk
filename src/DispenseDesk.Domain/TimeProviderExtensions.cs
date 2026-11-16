namespace DispenseDesk.Domain;

public static class TimeProviderExtensions
{
    /// <summary>
    /// Today's date in the pharmacy's local time zone. Expiry and script-validity checks must use this,
    /// never the UTC date: Brisbane is UTC+10, so before 10am the UTC date is still yesterday.
    /// See docs/DEBUGGING.md, case 3.
    /// </summary>
    public static DateOnly LocalToday(this TimeProvider clock) =>
        DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
}
