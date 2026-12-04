namespace ClinicReservationSystem.ViewModels;

public class ReservationReviewViewModel
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public DateTime ReservationDateTime { get; set; }
    public int ReservedCount { get; set; }
    public int Remaining => Math.Max(0, Infrastructure.BookingRules.Capacity - ReservedCount);
}
