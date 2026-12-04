using ClinicReservationSystem.Data;
using ClinicReservationSystem.Infrastructure;
using ClinicReservationSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicReservationSystem.Services;

public class ChangeRequestService(ClinicDbContext db, ReservationService reservationService)
{
    public Task<List<ChangeRequest>> GetPatientRequestsAsync(int patientId, CancellationToken ct = default) =>
        db.ChangeRequests.AsNoTracking().Include(x => x.Reservation).ThenInclude(x => x!.Department)
            .Include(x => x.RequestedDepartment).Where(x => x.Reservation!.PatientId == patientId)
            .OrderByDescending(x => x.ChangeRequestId).ToListAsync(ct);

    public Task<List<ChangeRequest>> GetAllAsync(CancellationToken ct = default) =>
        db.ChangeRequests.AsNoTracking().Include(x => x.Reservation).ThenInclude(x => x!.Patient)
            .Include(x => x.Reservation).ThenInclude(x => x!.Department).Include(x => x.RequestedDepartment)
            .OrderBy(x => x.ApprovalStatus == ApprovalStatuses.Pending ? 0 : 1)
            .ThenByDescending(x => x.ChangeRequestId).ToListAsync(ct);

    public async Task<(bool Success, string Message)> CreateAsync(int patientId, int reservationId,
        int targetDepartmentId, DateTime targetDateTime, CancellationToken ct = default)
    {
        targetDateTime = ClinicClock.Local(targetDateTime);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DatabaseLocks.PatientAsync(db, patientId, ct);
        var current = await db.Reservations.FirstOrDefaultAsync(x => x.ReservationId == reservationId && x.PatientId == patientId, ct);
        if (current is null) return (false, "予約が見つかりません。");
        if (current.ReservationStatus != ReservationStatuses.Reserved || current.ReservationDateTime <= ClinicClock.Now())
            return (false, "終了またはキャンセル済みの予約は変更できません。");
        if (ClinicClock.Now() >= current.ReservationDateTime.Date.Add(BookingRules.ChangeDeadline))
            return (false, "変更申請の受付は予約当日の午前6時までです。");
        if (current.DepartmentId == targetDepartmentId && current.ReservationDateTime == targetDateTime)
            return (false, "現在と同じ診療科・日時です。変更先を選んでください。");
        var validation = await reservationService.ValidateTargetAsync(targetDepartmentId, targetDateTime, ct);
        if (!validation.Success) return validation;
        if (await db.ChangeRequests.AnyAsync(x => x.ReservationId == reservationId && x.ApprovalStatus == ApprovalStatuses.Pending, ct))
            return (false, "すでに変更申請中です。先に現在の申請を取り下げてください。");
        var conflict = await reservationService.ValidatePatientConflictAsync(patientId, targetDepartmentId,
            targetDateTime, reservationId, ct);
        if (!conflict.Success) return conflict;
        var count = await db.Reservations.CountAsync(x => x.DepartmentId == targetDepartmentId &&
            x.ReservationDateTime == targetDateTime && x.ReservationStatus == ReservationStatuses.Reserved &&
            x.ReservationId != reservationId, ct);
        if (count >= BookingRules.Capacity) return (false, "変更希望の時間帯は満員（3/3件）です。");
        db.ChangeRequests.Add(new ChangeRequest
        {
            ReservationId = reservationId, RequestedDepartmentId = targetDepartmentId,
            RequestedReservationDateTime = targetDateTime,
            ChangeContent = $"診療科ID:{targetDepartmentId} / {targetDateTime:yyyy-MM-dd HH:mm}",
            ApprovalStatus = ApprovalStatuses.Pending, CreatedAt = ClinicClock.Now()
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (true, "変更申請を受け付けました。スタッフの承認後に変更が確定します。承認まで予約枠は確保されません。");
    }

    public async Task<(bool Success, string Message)> WithdrawAsync(int patientId, int changeRequestId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DatabaseLocks.PatientAsync(db, patientId, ct);
        var request = await db.ChangeRequests.Include(x => x.Reservation)
            .FirstOrDefaultAsync(x => x.ChangeRequestId == changeRequestId && x.Reservation!.PatientId == patientId, ct);
        if (request is null) return (false, "申請が見つかりません。");
        if (request.ApprovalStatus != ApprovalStatuses.Pending) return (false, "この申請はすでに処理されています。");
        request.ApprovalStatus = ApprovalStatuses.Withdrawn;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (true, "予約変更の申請を取り下げました。元の予約はそのままです。");
    }

    public async Task<(bool Success, string Message)> ApproveAsync(int requestId, CancellationToken ct = default)
    {
        var patientId = await db.ChangeRequests.AsNoTracking()
            .Where(x => x.ChangeRequestId == requestId).Select(x => (int?)x.Reservation!.PatientId).FirstOrDefaultAsync(ct);
        if (patientId is null) return (false, "申請が見つかりません。");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DatabaseLocks.PatientAsync(db, patientId.Value, ct);
        var request = await db.ChangeRequests.Include(x => x.Reservation)
            .FirstOrDefaultAsync(x => x.ChangeRequestId == requestId, ct);
        if (request?.Reservation is null) return (false, "申請が見つかりません。");
        if (request.ApprovalStatus != ApprovalStatuses.Pending) return (false, "この申請はすでに処理されています。");
        if (request.Reservation.ReservationStatus != ReservationStatuses.Reserved || request.Reservation.ReservationDateTime <= ClinicClock.Now())
            return (false, "元の予約が終了・キャンセル済みのため承認できません。申請を却下してください。");
        if (request.RequestedDepartmentId is null || request.RequestedReservationDateTime is null)
            return (false, "旧形式の申請です。患者に新しく申請してもらってください。");
        var departmentId = request.RequestedDepartmentId.Value;
        var at = request.RequestedReservationDateTime.Value;
        await DatabaseLocks.DayAsync(db, at.Date, ct);
        await DatabaseLocks.SlotAsync(db, departmentId, at, ct);
        var validation = await reservationService.ValidateTargetAsync(departmentId, at, ct);
        if (!validation.Success) return (false, $"承認不可：{validation.Message}");
        var conflict = await reservationService.ValidatePatientConflictAsync(patientId.Value, departmentId,
            at, request.ReservationId, ct);
        if (!conflict.Success) return (false, $"承認不可：{conflict.Message}");
        if (!await db.Users.AnyAsync(x => x.PatientId == patientId.Value && x.Role == Roles.Patient && !x.IsDisabled, ct))
            return (false, "対象アカウントは無効のため承認できません。");
        var count = await db.Reservations.CountAsync(x => x.DepartmentId == departmentId && x.ReservationDateTime == at &&
            x.ReservationStatus == ReservationStatuses.Reserved && x.ReservationId != request.ReservationId, ct);
        if (count >= BookingRules.Capacity) return (false, "変更先は満員（3/3件）のため承認できません。");
        request.Reservation.DepartmentId = departmentId;
        request.Reservation.ReservationDateTime = at;
        request.ApprovalStatus = ApprovalStatuses.Approved;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (true, "予約変更を承認し、診療科と日時を更新しました。");
    }

    public async Task<(bool Success, string Message)> RejectAsync(int requestId, CancellationToken ct = default)
    {
        var patientId = await db.ChangeRequests.AsNoTracking()
            .Where(x => x.ChangeRequestId == requestId).Select(x => (int?)x.Reservation!.PatientId).FirstOrDefaultAsync(ct);
        if (patientId is null) return (false, "申請が見つかりません。");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DatabaseLocks.PatientAsync(db, patientId.Value, ct);
        var request = await db.ChangeRequests.FirstOrDefaultAsync(x => x.ChangeRequestId == requestId, ct);
        if (request is null) return (false, "申請が見つかりません。");
        if (request.ApprovalStatus != ApprovalStatuses.Pending) return (false, "この申請はすでに処理されています。");
        request.ApprovalStatus = ApprovalStatuses.Rejected;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (true, "変更申請を却下しました。元の予約は変更されていません。");
    }
}
