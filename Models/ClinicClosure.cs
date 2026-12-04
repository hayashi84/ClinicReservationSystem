namespace ClinicReservationSystem.Models;

// SlotStartAt == null: whole-day closure. Otherwise it blocks that 30-minute slot.
public class ClinicClosure
{
    public int ClinicClosureId { get; set; }
    public DateTime Date { get; set; } // Date-only as Japanese wall-clock time
    public DateTime? SlotStartAt { get; set; } // null => all day
    public int? DepartmentId { get; set; } // null => all departments
    public Department? Department { get; set; }
    public string Reason { get; set; } = "臨時受付停止";
}
