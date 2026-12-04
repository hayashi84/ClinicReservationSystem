using ClinicReservationSystem.Infrastructure;
using ClinicReservationSystem.Models;
using ClinicReservationSystem.Services;

var passed = 0;
void Test(string name, bool value)
{
    if (!value) throw new Exception($"FAIL: {name}");
    passed++;
    Console.WriteLine($"PASS: {name}");
}

var dept = new Department { DepartmentId = 1, AvailableTime = "13:00-18:00", IsActive = true };
var day = ClinicClock.Today().AddDays(1);
Test("定員は3人", BookingRules.Capacity == 3);
Test("当日を含め予約可能日は3日", BookingRules.BookingDays == 3);
Test("今日", BookingRules.InBookingWindow(ClinicClock.Today().AddHours(14)));
Test("明後日", BookingRules.InBookingWindow(ClinicClock.Today().AddDays(2).AddHours(14)));
Test("3日後は不可", !BookingRules.InBookingWindow(ClinicClock.Today().AddDays(3).AddHours(14)));
Test("13時の枠", BookingRules.IsValidSlot(dept, day.AddHours(13)));
Test("17時半の枠", BookingRules.IsValidSlot(dept, day.AddHours(17).AddMinutes(30)));
Test("18時は枠外", !BookingRules.IsValidSlot(dept, day.AddHours(18)));
Test("13時15分は枠外", !BookingRules.IsValidSlot(dept, day.AddHours(13).AddMinutes(15)));
Test("秒数がつく時刻は不可", !BookingRules.IsValidSlot(dept, day.AddHours(13).AddSeconds(10)));
Test("13時と13時半は重ならない", !ReservationService.Overlap(day.AddHours(13), day.AddHours(13).AddMinutes(30)));
Test("13時と13時15分は重なる", ReservationService.Overlap(day.AddHours(13), day.AddHours(13).AddMinutes(15)));
Test("当日の日本時間計算", ClinicClock.Now().Kind == DateTimeKind.Unspecified);
Console.WriteLine($"{passed} checks passed. DBの同時予約テストは別途必要です。");
