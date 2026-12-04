using System.ComponentModel.DataAnnotations;

namespace ClinicReservationSystem.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "ログインIDを入力してください。")]
    [StringLength(80, ErrorMessage = "ログインIDは80文字以内で入力してください。")]
    public string UserId { get; set; } = "";
    [Required(ErrorMessage = "患者名を入力してください。")]
    [StringLength(100)]
    public string Name { get; set; } = "";
    [StringLength(200)]
    public string Contact { get; set; } = "";
    [EmailAddress(ErrorMessage = "メールアドレスの形式を確認してください。")]
    [StringLength(254)]
    public string? Email { get; set; }
    [Range(typeof(bool), "true", "true", ErrorMessage = "デモ利用に関する注意事項を確認してください。")]
    public bool AcceptDemoNotice { get; set; }
    [Required(ErrorMessage = "パスワードを入力してください。")]
    [StringLength(128, ErrorMessage = "パスワードは128文字以内で入力してください。")]
    public string Password { get; set; } = "";
    [Required(ErrorMessage = "確認用パスワードを入力してください。")]
    public string ConfirmPassword { get; set; } = "";
}
