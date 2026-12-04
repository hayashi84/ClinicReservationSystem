namespace ClinicReservationSystem.Models;

public static class Roles
{
    public const string Patient = "Patient";
    public const string Staff = "Staff";
}

public class AppUser
{
    public int AppUserId { get; set; }
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Patient;
    public int? PatientId { get; set; }
    public Patient? Patient { get; set; }
    public bool IsDisabled { get; set; }
    public bool IsDeleted { get; set; }
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    public string? Email { get; set; }
    public bool EmailVerified { get; set; }
    public string? VerificationTokenHash { get; set; }
    public DateTime? VerificationTokenExpiresAt { get; set; }
    public string? ResetTokenHash { get; set; }
    public DateTime? ResetTokenExpiresAt { get; set; }
}
