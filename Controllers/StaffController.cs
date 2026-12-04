using ClinicReservationSystem.Data;
using ClinicReservationSystem.Infrastructure;
using ClinicReservationSystem.Models;
using ClinicReservationSystem.Services;
using ClinicReservationSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace ClinicReservationSystem.Controllers;

[Authorize(Roles = Roles.Staff)]
public class StaffController(ClinicDbContext db, ChangeRequestService changes, ReservationService reservations, AccountService accounts) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateTime? date, int? departmentId, string? search, CancellationToken ct)
    {
        var day = date?.Date ?? ClinicClock.Today();
        var term = (search ?? "").Trim();
        var query = db.Reservations.AsNoTracking().Include(x => x.Patient).Include(x => x.Department)
            .Where(x => x.ReservationDateTime >= day && x.ReservationDateTime < day.AddDays(1));
        if (departmentId is not null) query = query.Where(x => x.DepartmentId == departmentId);
        if (term.Length > 0)
        {
            var normalized = term.Length > 100 ? term[..100] : term;
            var escaped = normalized.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var byNumber = int.TryParse(normalized, out var reservationNumber) ? reservationNumber : -1;
            query = query.Where(x => x.ReservationId == byNumber ||
                EF.Functions.ILike(x.Patient!.Name, $"%{escaped}%", "\\"));
        }
        var allDepartments = await db.Departments.AsNoTracking().OrderBy(x => x.DepartmentId).ToListAsync(ct);
        var slotRows = new List<StaffSlotRow>();
        foreach (var dep in allDepartments.Where(d => departmentId == null || d.DepartmentId == departmentId))
        {
            slotRows.Add(new StaffSlotRow {DepartmentId = dep.DepartmentId, DepartmentName = dep.DepartmentName,
                Slots = await reservations.GetSlotsAsync(dep.DepartmentId, day, ct: ct)});
        }
        return View(new StaffDashboardViewModel
        {
            Date = day, DepartmentId = departmentId, Search = term,
            Departments = allDepartments,
            Reservations = await query.OrderBy(x => x.ReservationDateTime).ThenBy(x => x.DepartmentId).ToListAsync(ct),
            SlotRows = slotRows,
            WaitTimes = await db.WaitTimes.AsNoTracking().Include(x => x.Department).OrderBy(x => x.DepartmentId).ToListAsync(ct),
            Closures = await db.ClinicClosures.AsNoTracking().Include(x => x.Department)
                .Where(x => x.Date >= ClinicClock.Today().AddDays(-1))
                .OrderBy(x => x.Date).ThenBy(x => x.SlotStartAt).Take(100).ToListAsync(ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Users(string? search, CancellationToken ct)
    {
        var term = (search ?? "").Trim();
        var q = db.Users.AsNoTracking().Include(x => x.Patient).Where(x => x.Role == Roles.Patient && !x.IsDeleted);
        if (term.Length > 0)
        {
            var s = term.Length > 80 ? term[..80] : term;
            var escaped = s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            q = q.Where(x => EF.Functions.ILike(x.Username, $"%{escaped}%", "\\") ||
                (x.Patient != null && EF.Functions.ILike(x.Patient.Name, $"%{escaped}%", "\\")));
        }
        ViewBag.UserSearch = term;
        return View(await q.OrderBy(x => x.AppUserId).Take(100).ToListAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetUserDisabled(int id, bool disabled, CancellationToken ct)
    {
        Notify(await accounts.SetPatientDisabledAsync(id, disabled, ct));
        return RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> ChangeRequests(CancellationToken ct) => View(await changes.GetAllAsync(ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        Notify(await changes.ApproveAsync(id, ct));
        return RedirectToAction(nameof(ChangeRequests));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, CancellationToken ct)
    {
        Notify(await changes.RejectAsync(id, ct));
        return RedirectToAction(nameof(ChangeRequests));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateWait(int departmentId, int waitMinutes, CancellationToken ct)
    {
        var wait = await db.WaitTimes.FirstOrDefaultAsync(x => x.DepartmentId == departmentId, ct);
        if (wait is null || waitMinutes is < 0 or > 600) Notify((false, "待ち時間は0～600分で入力してください。"));
        else
        {
            wait.WaitMinutes = waitMinutes;
            wait.UpdatedAt = ClinicClock.Now();
            wait.IsPublished = true;
            await db.SaveChangesAsync(ct);
            Notify((true, "待ち時間の目安を更新しました。"));
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateDepartment(int departmentId, string opening, string closing,
        bool isActive, CancellationToken ct)
    {
        var department = await db.Departments.FirstOrDefaultAsync(x => x.DepartmentId == departmentId, ct);
        if (department is null) Notify((false, "診療科が見つかりません。"));
        else if (!TimeSpan.TryParseExact(opening, @"hh\:mm", CultureInfo.InvariantCulture, out var start) ||
                 !TimeSpan.TryParseExact(closing, @"hh\:mm", CultureInfo.InvariantCulture, out var end) ||
                 start < TimeSpan.Zero || end > TimeSpan.FromDays(1) || end <= start ||
                 (end - start).Ticks % TimeSpan.FromMinutes(BookingRules.SlotMinutes).Ticks != 0 ||
                 start.Minutes % BookingRules.SlotMinutes != 0 || end.Minutes % BookingRules.SlotMinutes != 0)
            Notify((false, "受付時間は30分刻みで、開始時間より終了時間を遅くしてください。"));
        else
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            for (var offset = 0; offset < BookingRules.BookingDays; offset++)
                await DatabaseLocks.DayAsync(db, ClinicClock.Today().AddDays(offset), ct);
            department.AvailableTime = start.ToString(@"hh\:mm") + "-" + end.ToString(@"hh\:mm");
            department.IsActive = isActive;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            Notify((true, "診療科の受付設定を更新しました。既存予約は変更されません。"));
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddClosure(DateTime date, int? departmentId, string? slotTime,
        string reason, bool acknowledgeExisting, CancellationToken ct)
    {
        var day = date.Date;
        reason = (reason ?? "").Trim();
        DateTime? slotAt = null;
        if (!string.IsNullOrWhiteSpace(slotTime))
        {
            if (!TimeSpan.TryParseExact(slotTime, @"hh\:mm", CultureInfo.InvariantCulture, out var value) ||
                value < TimeSpan.Zero || value >= TimeSpan.FromDays(1) ||
                value.Ticks % TimeSpan.FromMinutes(BookingRules.SlotMinutes).Ticks != 0)
            {
                Notify((false, "受付停止の時間は30分刻みで選択してください。"));
                return RedirectToAction(nameof(Index));
            }
            slotAt = day.Add(value);
        }
        if (day < ClinicClock.Today() || day > ClinicClock.Today().AddYears(2))
            Notify((false, "日付は今日から2年以内を指定してください。"));
        else if (reason.Length is < 1 or > 200)
            Notify((false, "理由は1～200文字で入力してください。"));
        else if (departmentId is not null && !await db.Departments.AnyAsync(x => x.DepartmentId == departmentId, ct))
            Notify((false, "診療科を確認してください。"));
        else if (slotAt is not null && departmentId is int specificDepartment &&
                 !BookingRules.IsValidSlot((await db.Departments.FirstAsync(x => x.DepartmentId == specificDepartment, ct)), slotAt.Value))
            Notify((false, "この診療科の診療時間内の30分枠を選んでください。"));
        else
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await DatabaseLocks.DayAsync(db, day, ct);
            var existing = await db.ClinicClosures.AnyAsync(x => x.Date == day && x.DepartmentId == departmentId &&
                x.SlotStartAt == slotAt, ct);
            if (existing) Notify((false, "同じ受付停止設定がすでに登録されています。"));
            else
            {
                var affected = await db.Reservations.CountAsync(x => x.ReservationStatus == ReservationStatuses.Reserved &&
                    x.ReservationDateTime >= day && x.ReservationDateTime < day.AddDays(1) &&
                    (departmentId == null || x.DepartmentId == departmentId) &&
                    (slotAt == null || x.ReservationDateTime == slotAt), ct);
                if (affected > 0 && !acknowledgeExisting)
                    Notify((false, $"対象には既存予約が{affected}件あります。予約者への対応を確認し、チェックを入れて再登録してください。"));
                else
                {
                    db.ClinicClosures.Add(new ClinicClosure {Date = day, SlotStartAt = slotAt,
                        DepartmentId = departmentId, Reason = reason});
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                    Notify((true, $"受付停止を登録しました。既存の予約{affected}件は自動キャンセルされません。"));
                }
            }
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveClosure(int id, CancellationToken ct)
    {
        var closure = await db.ClinicClosures.FirstOrDefaultAsync(x => x.ClinicClosureId == id, ct);
        if (closure is null) Notify((false, "休診設定が見つかりません。"));
        else
        {
            db.ClinicClosures.Remove(closure);
            await db.SaveChangesAsync(ct);
            Notify((true, "休診設定を解除しました。"));
        }
        return RedirectToAction(nameof(Index));
    }

    private void Notify((bool Success, string Message) result)
    {
        TempData["StaffSuccess"] = result.Success;
        TempData["StaffMessage"] = result.Message;
    }
}
