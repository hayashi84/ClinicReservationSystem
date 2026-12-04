namespace ClinicReservationSystem.Models;

public class ChangeRequest
{
    public int ChangeRequestId { get; set; }
    public int ReservationId { get; set; }
    public string ChangeContent { get; set; } = ""; // historical compatibility
    public string ApprovalStatus { get; set; } = ApprovalStatuses.Pending;
    public int? RequestedDepartmentId { get; set; }
    public DateTime? RequestedReservationDateTime { get; set; }
    public DateTime? CreatedAt { get; set; }
    public Reservation? Reservation { get; set; }
    public Department? RequestedDepartment { get; set; }
    public string RequestedDateTimeText => RequestedReservationDateTime?.ToString("yyyy/MM/dd HH:mm") ?? "旧形式の申請";
}

public static class ApprovalStatuses
{
    public const string Pending = "申請中";
    public const string Approved = "承認済";
    public const string Rejected = "却下";
    public const string Withdrawn = "取り下げ";
}
