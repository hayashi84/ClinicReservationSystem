using ClinicReservationSystem.Data;
using ClinicReservationSystem.Infrastructure;
using ClinicReservationSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicReservationSystem.Services;

public record ReservationSlot(DateTime StartAt, int ReservedCount, bool CanBook, string StatusText)
{
    public bool IsFull => ReservedCount >= BookingRules.Capacity;
    public int Remaining => Math.Max(0, BookingRules.Capacity - ReservedCount);
}

public class ReservationService(ClinicDbContext db)
{
    public const int MaxPerSlot = BookingRules.Capacity;

    // For patients, show not only the number of seats but also their own booking conflicts.
    public async Task<List<ReservationSlot>> GetSlotsAsync(int departmentId, DateTime date,
        int? patientId = null, int? excludeReservationId = null, CancellationToken ct = default)
    {
        var department = await db.Departments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.DepartmentId == departmentId, ct);
        if (department is null || !BookingRules.TryHours(department, out var opening, out var closing)) return new();
        var day = date.Date;
        var counts = await db.Reservations.AsNoTracking()
            .Where(x => x.DepartmentId == departmentId && x.ReservationDateTime >= day &&
                        x.ReservationDateTime < day.AddDays(1) && x.ReservationStatus == ReservationStatuses.Reserved)
            .GroupBy(x => x.ReservationDateTime)
            .Select(g => new { StartAt = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StartAt, x => x.Count, ct);

        var closures = await db.ClinicClosures.AsNoTracking()
            .Where(x => x.Date == day && (x.DepartmentId == null || x.DepartmentId == departmentId))
            .ToListAsync(ct);
        var patientReservations = patientId is null ? new List<Reservation>() :
            await db.Reservations.AsNoTracking().Where(x => x.PatientId == patientId &&
                x.ReservationStatus == ReservationStatuses.Reserved &&
                x.ReservationDateTime >= day && x.ReservationDateTime < day.AddDays(1) &&
                x.ReservationId != excludeReservationId).ToListAsync(ct);
        var sameDeptBooked = patientReservations.Any(x => x.DepartmentId == departmentId);

        var slots = new List<ReservationSlot>();
        for (var t = opening; t + TimeSpan.FromMinutes(BookingRules.SlotMinutes) <= closing;
             t += TimeSpan.FromMinutes(BookingRules.SlotMinutes))
        {
            var at = day.Add(t);
            counts.TryGetValue(at, out var count);
            var closure = closures.FirstOrDefault(x => x.SlotStartAt is null || x.SlotStartAt == at);
            var blocked = !department.IsActive ? "この診療科は受付停止中" :
                closure is not null ? $"受付停止（{closure.Reason}）" :
                !BookingRules.InBookingWindow(at) ? "予約対象期間外" :
                at <= ClinicClock.Now() ? "受付終了" : null;
            var conflict = sameDeptBooked ? "この診療科は同じ日に予約済み" :
                patientReservations.Any(x => Overlap(x.ReservationDateTime, at)) ? "同じ時間帯に別の予約あり" : null;
            var status = blocked ?? (count >= MaxPerSlot ? $"満員（{count}/{MaxPerSlot}件）・予約不可" :
                conflict ?? $"残り{MaxPerSlot-count}枠（{count}/{MaxPerSlot}件予約済み）");
            slots.Add(new ReservationSlot(at, count, blocked is null && conflict is null && count < MaxPerSlot, status));
        }
        return slots;
    }

    public static bool Overlap(DateTime a, DateTime b) =>
        a < b.AddMinutes(BookingRules.SlotMinutes) && b < a.AddMinutes(BookingRules.SlotMinutes);

    // This is called under the patient advisory lock by CreateAsync/ApproveAsync.
    // Same day + same department is forbidden, even with a different time.
    public async Task<(bool Success, string Message)> ValidatePatientConflictAsync(int patientId,
        int departmentId, DateTime at, int? exceptReservationId, CancellationToken ct)
    {
        var reservations = await db.Reservations.AsNoTracking()
            .Where(x => x.PatientId == patientId && x.ReservationStatus == ReservationStatuses.Reserved &&
                        x.ReservationId != exceptReservationId &&
                        x.ReservationDateTime >= at.Date && x.ReservationDateTime < at.Date.AddDays(1))
            .Select(x => new {x.DepartmentId, x.ReservationDateTime}).ToListAsync(ct);
        if (reservations.Any(x => x.DepartmentId == departmentId))
            return (false, "同じ日に同じ診療科は1件までしか予約できません。");
        if (reservations.Any(x => Overlap(x.ReservationDateTime, at)))
            return (false, "同じ時間帯に別の診療科の予約があります。重なる時間には予約できません。");
        return (true, "");
    }

    public async Task<(bool Success, string Message)> ValidateTargetAsync(int departmentId, DateTime at, CancellationToken ct)
    {
        if (at.Kind == DateTimeKind.Utc) return (false, "日時は日本時間で指定してください。");
        if (!BookingRules.InBookingWindow(at)) return (false, "予約できるのは今日・明日・明後日の3日間です。");
        if (at <= ClinicClock.Now()) return (false, "すでに過ぎた時間は予約できません。");
        var department = await db.Departments.AsNoTracking().FirstOrDefaultAsync(x => x.DepartmentId == departmentId, ct);
        if (department is null || !department.IsActive) return (false, "この診療科では現在予約を受け付けていません。");
        if (!BookingRules.IsValidSlot(department, at))
            return (false, "表示された診療時間内の30分枠から選んでください。");
        if (await db.ClinicClosures.AsNoTracking().AnyAsync(x => x.Date == at.Date &&
            (x.DepartmentId == null || x.DepartmentId == departmentId) &&
            (x.SlotStartAt == null || x.SlotStartAt == at), ct))
            return (false, "この時間帯は受付停止中のため予約できません。");
        return (true, "");
    }

    public async Task<(bool Success, string Message, int ReservedCount)> PreviewAsync(
        int patientId, int departmentId, DateTime at, CancellationToken ct = default)
    {
        at = ClinicClock.Local(at);
        var valid = await ValidateTargetAsync(departmentId, at, ct);
        if (!valid.Success) return (false, valid.Message, 0);
        var conflict = await ValidatePatientConflictAsync(patientId, departmentId, at, null, ct);
        if (!conflict.Success) return (false, conflict.Message, 0);
        var count = await db.Reservations.CountAsync(x => x.DepartmentId == departmentId &&
            x.ReservationDateTime == at && x.ReservationStatus == ReservationStatuses.Reserved, ct);
        if (count >= MaxPerSlot) return (false, "この時間帯は満員（3/3件）です。", count);
        return (true, "", count);
    }

    public async Task<(bool Success, string Message)> CreateAsync(int patientId, int departmentId, DateTime at, CancellationToken ct = default)
    {
        at = ClinicClock.Local(at);
        var validation = await ValidateTargetAsync(departmentId, at, ct);
        if (!validation.Success) return validation;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DatabaseLocks.PatientAsync(db, patientId, ct);
        await DatabaseLocks.DayAsync(db, at.Date, ct);
        await DatabaseLocks.SlotAsync(db, departmentId, at, ct);
        validation = await ValidateTargetAsync(departmentId, at, ct);
        if (!validation.Success) return validation;
        if (!await db.Users.AnyAsync(x => x.PatientId == patientId && !x.IsDisabled && x.Role == Roles.Patient, ct))
            return (false, "このアカウントでは予約できません。");
        if (!await db.Patients.AnyAsync(x => x.PatientId == patientId, ct))
            return (false, "患者情報が見つかりません。");
        var conflict = await ValidatePatientConflictAsync(patientId, departmentId, at, null, ct);
        if (!conflict.Success) return conflict;
        var count = await db.Reservations.CountAsync(x => x.DepartmentId == departmentId &&
            x.ReservationDateTime == at && x.ReservationStatus == ReservationStatuses.Reserved, ct);
        if (count >= MaxPerSlot) return (false, "この時間帯は満員（3/3件）のため予約できません。");
        var reservation = new Reservation {PatientId = patientId, DepartmentId = departmentId,
            ReservationDateTime = at, ReservationStatus = ReservationStatuses.Reserved};
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (true, $"予約番号 {reservation.ReservationId}：{at:yyyy/MM/dd HH:mm} の予約が完了しました。");
    }

    public Task<List<Reservation>> GetPatientReservationsAsync(int patientId, CancellationToken ct = default) =>
        db.Reservations.AsNoTracking().Include(x => x.Department).Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.ReservationDateTime).ToListAsync(ct);

    public async Task<(bool Success, string Message)> CancelAsync(int reservationId, int patientId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DatabaseLocks.PatientAsync(db, patientId, ct);
        var reservation = await db.Reservations.FirstOrDefaultAsync(x => x.ReservationId == reservationId && x.PatientId == patientId, ct);
        if (reservation is null) return (false, "予約が見つかりません。");
        if (reservation.ReservationStatus == ReservationStatuses.Cancelled) return (false, "この予約はすでにキャンセル済みです。");
        if (reservation.ReservationDateTime <= ClinicClock.Now()) return (false, "診察時間を過ぎた予約はキャンセルできません。");
        reservation.ReservationStatus = ReservationStatuses.Cancelled;
        var pending = await db.ChangeRequests.Where(x => x.ReservationId == reservationId &&
            x.ApprovalStatus == ApprovalStatuses.Pending).ToListAsync(ct);
        foreach (var req in pending) req.ApprovalStatus = ApprovalStatuses.Withdrawn;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (true, $"予約番号 {reservationId} をキャンセルしました。変更申請がある場合は取り下げられます。");
    }
}
