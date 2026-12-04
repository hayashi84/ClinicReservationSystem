using ClinicReservationSystem.Models;
using ClinicReservationSystem.Services;
using ClinicReservationSystem.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace ClinicReservationSystem.Controllers;

public class AccountController(AccountService accounts, IRecoveryEmailService mail) : Controller
{
    private int UserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    [AllowAnonymous, HttpGet]
    public IActionResult Login() => View(new LoginViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await accounts.AuthenticateAsync(model.UserId, model.Password, ct);
        if (user is null) { model.ErrorMessage = "IDまたはパスワードが正しくありません。"; return View(model); }
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.AppUserId.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role),
            new("session_stamp", user.SecurityStamp)
        };
        if (user.PatientId is not null) claims.Add(new Claim("patient_id", user.PatientId.Value.ToString()));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        return user.Role == Roles.Staff ? RedirectToAction("Index", "Staff") : RedirectToAction("Index", "Home");
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("registration")]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (model.Password != model.ConfirmPassword)
        { ModelState.AddModelError(nameof(model.ConfirmPassword), "パスワードが一致しません。"); return View(model); }
        var result = await accounts.RegisterAsync(model.UserId, model.Name, model.Contact, model.Password, model.Email, ct);
        if (!result.Success) { ModelState.AddModelError("", result.Message); return View(model); }
        TempData["AccountMessage"] = result.Message;
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Privacy() => View();

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> VerifyEmail(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) return BadRequest();
        Response.Headers["Cache-Control"] = "no-store";
        TempData["AccountMessage"] = await accounts.VerifyEmailAsync(token, ct)
            ? "メールアドレスの確認が完了しました。" : "リンクが無効または期限切れです。";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult ForgotPassword() => View(new RequestResetViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("recovery")]
    public async Task<IActionResult> ForgotPassword(RequestResetViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (!mail.IsConfigured)
        {
            ModelState.AddModelError("", "メール送信機能が未設定のため、現在は再設定メールを送れません。管理者にお問い合わせください。");
            return View(model);
        }
        await accounts.RequestPasswordResetAsync(model.Email, ct);
        TempData["AccountMessage"] = "登録・確認済みメールアドレスの場合は再設定メールを送ります。";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult ResendVerification() => View(new RequestResetViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("recovery")]
    public async Task<IActionResult> ResendVerification(RequestResetViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (!mail.IsConfigured)
        {
            ModelState.AddModelError("", "メール送信機能が未設定です。");
            return View(model);
        }
        await accounts.ResendVerificationAsync(model.Email, ct);
        TempData["AccountMessage"] = "登録済みの未確認メールアドレスの場合、確認メールを送ります。";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult ResetPassword(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 256) return BadRequest();
        Response.Headers["Cache-Control"] = "no-store";
        return View(new ResetPasswordViewModel {Token = token});
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("recovery")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (model.NewPassword != model.ConfirmPassword)
        { ModelState.AddModelError("", "確認用パスワードが一致しません。"); return View(model); }
        if (!accounts.ValidNewPassword(model.NewPassword))
        { ModelState.AddModelError("", "新しいパスワードの長さを確認してください。"); return View(model); }
        if (!await accounts.ResetPasswordAsync(model.Token, model.NewPassword, ct))
        { ModelState.AddModelError("", "再設定リンクが無効または期限切れです。"); return View(model); }
        TempData["AccountMessage"] = "パスワードを変更しました。新しいパスワードでログインしてください。";
        return RedirectToAction(nameof(Login));
    }

    [Authorize(Roles = Roles.Patient), HttpGet]
    public IActionResult Settings() => View(new ChangePasswordViewModel());

    [Authorize(Roles = Roles.Patient), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("Settings", model);
        if (model.NewPassword != model.ConfirmPassword)
        { ModelState.AddModelError("", "新しいパスワードが一致しません。"); return View("Settings", model); }
        var result = await accounts.ChangePasswordAsync(UserId, model.CurrentPassword, model.NewPassword, ct);
        if (!result.Success) { ModelState.AddModelError("", result.Message); return View("Settings", model); }
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["AccountMessage"] = result.Message;
        return RedirectToAction(nameof(Login));
    }

    [Authorize(Roles = Roles.Patient), HttpGet]
    public IActionResult ChangeEmail() => View(new ChangeEmailViewModel());

    [Authorize(Roles = Roles.Patient), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeEmail(ChangeEmailViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var result = await accounts.ChangeEmailAsync(UserId, model.CurrentPassword, model.Email, ct);
        if (!result.Success) { ModelState.AddModelError("", result.Message); return View(model); }
        TempData["AccountMessage"] = result.Message;
        return RedirectToAction(nameof(Settings));
    }

    [Authorize(Roles = Roles.Patient), HttpGet]
    public IActionResult CloseAccount() => View(new CloseAccountViewModel());

    [Authorize(Roles = Roles.Patient), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseAccount(CloseAccountViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (!await accounts.VerifyPasswordAsync(UserId, model.CurrentPassword, ct))
        { ModelState.AddModelError("", "パスワードが正しくありません。"); return View(model); }
        await accounts.ClosePatientAccountAsync(UserId, ct);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["AccountMessage"] = "アカウントを終了しました。予約履歴は個人情報を削除した形で保持されます。";
        return RedirectToAction(nameof(Login));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult Denied() => Content("この画面へのアクセス権限がありません。");
}
