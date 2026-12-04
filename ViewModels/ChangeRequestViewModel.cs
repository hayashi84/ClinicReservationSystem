using ClinicReservationSystem.Models;

namespace ClinicReservationSystem.ViewModels;

public class ChangeRequestViewModel
{
    public int ReservationId { get; set; }
    public DateTime CurrentReservationDateTime { get; set; }
    public string CurrentDepartmentName { get; set; } = "";
    public int CurrentDepartmentId { get; set; }
    public int DepartmentId { get; set; }
    public List<Department> Departments { get; set; } = new();
    public List<ReservationDayViewModel> Days { get; set; } = new();
}
