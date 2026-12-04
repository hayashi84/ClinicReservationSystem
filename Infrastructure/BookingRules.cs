using System.Globalization;
using ClinicReservationSystem.Models;

namespace ClinicReservationSystem.Infrastructure;

public static class BookingRules
{
    public const int Capacity = 3;
    public const int BookingDays = 3; // Today, tomorrow and the day after tomorrow
    public const int SlotMinutes = 30;
    public static readonly TimeSpan ChangeDeadline = TimeSpan.FromHours(6);

    public static bool InBookingWindow(DateTime slot) =>
        slot.Date >= ClinicClock.Today() && slot.Date < ClinicClock.Today().AddDays(BookingDays);

    public static bool TryHours(Department department, out TimeSpan start, out TimeSpan end)
    {
        start = default; end = default;
        var parts = department.AvailableTime.Split('-', StringSplitOptions.TrimEntries);
        return parts.Length == 2 &&
               TimeSpan.TryParseExact(parts[0], @"hh\:mm", CultureInfo.InvariantCulture, out start) &&
               TimeSpan.TryParseExact(parts[1], @"hh\:mm", CultureInfo.InvariantCulture, out end) &&
               start >= TimeSpan.Zero && end <= TimeSpan.FromDays(1) && end > start;
    }

    public static bool IsValidSlot(Department department, DateTime time)
    {
        if (time.Second != 0 || time.Millisecond != 0 || time.Ticks % TimeSpan.TicksPerSecond != 0)
            return false;
        if (!TryHours(department, out var start, out var end)) return false;
        var duration = TimeSpan.FromMinutes(SlotMinutes);
        var t = time.TimeOfDay;
        return t >= start && t + duration <= end && (t - start).Ticks % duration.Ticks == 0;
    }

    public static int LockSlotKey(DateTime time) =>
        checked((int)(time.Date - new DateTime(2020, 1, 1)).TotalDays * 48 + time.Hour * 2 + time.Minute / 30);
}
