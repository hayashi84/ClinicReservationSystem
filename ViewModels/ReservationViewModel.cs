using ClinicReservationSystem.Models;
using ClinicReservationSystem.Services;

namespace ClinicReservationSystem.ViewModels;

public class ReservationViewModel
{
    public List<Department> Departments { get; set; } = new();
    public int SelectedDepartmentId { get; set; }
    public List<ReservationDayViewModel> Days { get; set; } = new();
}

public class ReservationDayViewModel
{
    public DateTime Date { get; set; }
    public List<ReservationSlot> Slots { get; set; } = new();
}
