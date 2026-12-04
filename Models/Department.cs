namespace ClinicReservationSystem.Models;

public class Department
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public string AvailableTime { get; set; } = "13:00-18:00";
    public bool IsActive { get; set; } = true;
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<WaitTime> WaitTimes { get; set; } = new List<WaitTime>();
    public ICollection<ClinicClosure> Closures { get; set; } = new List<ClinicClosure>();
}
