using ClinicReservationSystem.Data;
using ClinicReservationSystem.Infrastructure;
using ClinicReservationSystem.Models;
using ClinicReservationSystem.Services;
using ClinicReservationSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ClinicReservationSystem.Controllers;

[Authorize(Roles = Roles.Patient)]
public class ReservationController(ClinicDbContext db, ReservationService reservations,
    ChangeRequestService changes) : Controller
{
    private int PatientId => int.Parse(User.FindFirstValue("patient_id") ?? throw new InvalidOperationException("Patient claim is missing."));

    [HttpGet]
    public async Task<IActionResult> Index(int? departmentId, CancellationToken ct)
    {
        var departments = await db.Departments.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.DepartmentId).ToListAsync(ct);
        var selected = departments.Any(x => x.DepartmentId == departmentId) ? departmentId!.Value : departments.FirstOrDefault()?.DepartmentId ?? 0;
        var model = new ReservationViewModel {Departments = departments, SelectedDepartmentId = selected};
        for (var i = 0; i < BookingRules.BookingDays && selected != 0; i++)
        {
            var date = ClinicClock.Today().AddDays(i);
            model.Days.Add(new ReservationDayViewModel {Date = date, Slots = await reservations.GetSlotsAsync(selected, date, PatientId, ct: ct)});
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Review(int departmentId, DateTime reservationDateTime, CancellationToken ct)
    {
        var preview = await reservations.PreviewAsync(PatientId, departmentId, reservationDateTime, ct);
        if (!preview.Success)
        {
            SetMessage((false, preview.Message));
            return RedirectToAction(nameof(Index), new {departmentId});
        }
        var department = await db.Departments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.DepartmentId == departmentId, ct);
        if (department is null) return NotFound();
        return View(new ReservationReviewViewModel
        {
            DepartmentId = departmentId, DepartmentName = department.DepartmentName,
            ReservationDateTime = ClinicClock.Local(reservationDateTime), ReservedCount = preview.ReservedCount
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int departmentId, DateTime reservationDateTime, CancellationToken ct)
    {
        var result = await reservations.CreateAsync(PatientId, departmentId, reservationDateTime, ct);
        SetMessage(result);
        return RedirectToAction(result.Success ? nameof(Confirm) : nameof(Index), result.Success ? null : new {departmentId});
    }

    [HttpGet]
    public async Task<IActionResult> Confirm(CancellationToken ct)
    {
        ViewBag.ChangeRequests = await changes.GetPatientRequestsAsync(PatientId, ct);
        return View(await reservations.GetPatientReservationsAsync(PatientId, ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int reservationId, CancellationToken ct)
    {
        SetMessage(await reservations.CancelAsync(reservationId, PatientId, ct));
        return RedirectToAction(nameof(Confirm));
    }

    [HttpGet]
    public async Task<IActionResult> Change(int reservationId, int? departmentId, CancellationToken ct)
    {
        var reservation = await db.Reservations.AsNoTracking().Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.ReservationId == reservationId && x.PatientId == PatientId, ct);
        if (reservation is null) return NotFound();
        if (reservation.ReservationStatus != ReservationStatuses.Reserved || reservation.ReservationDateTime <= ClinicClock.Now())
            return RedirectToAction(nameof(Confirm));
        var departments = await db.Departments.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.DepartmentId).ToListAsync(ct);
        var chosen = departments.Any(x => x.DepartmentId == departmentId) ? departmentId!.Value : reservation.DepartmentId;
        var model = new ChangeRequestViewModel
        {
            ReservationId = reservationId, CurrentDepartmentName = reservation.Department?.DepartmentName ?? "",
            CurrentReservationDateTime = reservation.ReservationDateTime, CurrentDepartmentId = reservation.DepartmentId, DepartmentId = chosen, Departments = departments
        };
        for (var i = 0; i < BookingRules.BookingDays; i++)
        {
            var day = ClinicClock.Today().AddDays(i);
            model.Days.Add(new ReservationDayViewModel {Date = day, Slots = await reservations.GetSlotsAsync(chosen, day, PatientId, reservationId, ct)});
        }
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Change(int reservationId, int departmentId, DateTime? selectedDateTime, CancellationToken ct)
    {
        if (selectedDateTime is null)
        {
            SetMessage((false, "変更する日時を1つ選択してください。"));
            return RedirectToAction(nameof(Change), new {reservationId, departmentId});
        }
        SetMessage(await changes.CreateAsync(PatientId, reservationId, departmentId, selectedDateTime.Value, ct));
        return RedirectToAction(nameof(Confirm));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(int changeRequestId, CancellationToken ct)
    {
        SetMessage(await changes.WithdrawAsync(PatientId, changeRequestId, ct));
        return RedirectToAction(nameof(Confirm));
    }

    private void SetMessage((bool Success, string Message) result)
    {
        TempData["ReservationSuccess"] = result.Success;
        TempData["ReservationMessage"] = result.Message;
    }
}
