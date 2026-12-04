using ClinicReservationSystem.Models;
using ClinicReservationSystem.Services;

namespace ClinicReservationSystem.ViewModels;

public class StaffSlotRow
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public List<ReservationSlot> Slots { get; set; } = new();
}

public class StaffDashboardViewModel
{
    public DateTime Date { get; set; }
    public int? DepartmentId { get; set; }
    public string Search { get; set; } = "";
    public List<Department> Departments { get; set; } = new();
    public List<Reservation> Reservations { get; set; } = new();
    public List<StaffSlotRow> SlotRows { get; set; } = new();
    public List<WaitTime> WaitTimes { get; set; } = new();
    public List<ClinicClosure> Closures { get; set; } = new();
}
