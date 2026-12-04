using System.ComponentModel.DataAnnotations;

namespace ClinicReservationSystem.ViewModels;

public class ChangePasswordViewModel
{
    [Required] public string CurrentPassword { get; set; } = "";
    [Required] public string NewPassword { get; set; } = "";
    [Required] public string ConfirmPassword { get; set; } = "";
}

public class CloseAccountViewModel
{
    [Required] public string CurrentPassword { get; set; } = "";
    [Range(typeof(bool), "true", "true", ErrorMessage = "確認事項にチェックを入れてください。")]
    public bool Confirm { get; set; }
}

public class RequestResetViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
}

public class ChangeEmailViewModel
{
    [Required] public string CurrentPassword { get; set; } = "";
    [EmailAddress] public string? Email { get; set; }
}

public class ResetPasswordViewModel
{
    [Required] public string Token { get; set; } = "";
    [Required] public string NewPassword { get; set; } = "";
    [Required] public string ConfirmPassword { get; set; } = "";
}
