namespace ClinicReservationSystem.Models;

public class Reservation
{
    public int ReservationId { get; set; }
    public int PatientId { get; set; }
    public DateTime ReservationDateTime { get; set; }
    public int DepartmentId { get; set; }
    public string ReservationStatus { get; set; } = ReservationStatuses.Reserved;

    public Patient? Patient { get; set; }
    public Department? Department { get; set; }
    public ICollection<ChangeRequest> ChangeRequests { get; set; } = new List<ChangeRequest>();
}

public static class ReservationStatuses
{
    public const string Reserved = "予約済み";
    public const string Cancelled = "キャンセル";
}
