namespace ClinicReservationSystem.Infrastructure;

public static class ClinicClock
{
    private static readonly TimeZoneInfo Japan = GetJapanZone();
    private static TimeZoneInfo GetJapanZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time"); }
    }

    // Database columns are timestamp WITHOUT time zone; save Japan local wall-clock times
    // with Kind=Unspecified. Never use DateTime.Now on the hosting server.
    public static DateTime Now() => DateTime.SpecifyKind(
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Japan), DateTimeKind.Unspecified);
    public static DateTime Today() => Now().Date;
    public static DateTime Local(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
}
