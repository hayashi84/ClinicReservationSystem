using System.ComponentModel.DataAnnotations;

namespace ClinicReservationSystem.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "IDを入力してください。")]
    public string UserId { get; set; } = "";
    [Required(ErrorMessage = "パスワードを入力してください。")]
    public string Password { get; set; } = "";
    public string? ErrorMessage { get; set; }
}
