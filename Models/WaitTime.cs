namespace ClinicReservationSystem.Models;

public class WaitTime
{
    public int WaitTimeId { get; set; }
    public int DepartmentId { get; set; }
    public int WaitMinutes { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsPublished { get; set; }
    public Department? Department { get; set; }
}
