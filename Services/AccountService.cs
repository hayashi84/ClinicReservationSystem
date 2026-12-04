using ClinicReservationSystem.Data;
using ClinicReservationSystem.Infrastructure;
using ClinicReservationSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace ClinicReservationSystem.Services;

public class AccountService(ClinicDbContext db, IPasswordHasher<AppUser> hasher,
    IHostEnvironment environment, IConfiguration config, IRecoveryEmailService emailService,
    ILogger<AccountService> logger)
{
    public async Task<(bool Success, string Message, AppUser? User)> RegisterAsync(string username,
        string name, string contact, string password, string? email, CancellationToken ct)
    {
        username = (username ?? "").Trim().ToLowerInvariant();
        name = (name ?? "").Trim(); contact = (contact ?? "").Trim();
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        var staffName = config["BootstrapStaff:Username"]?.Trim().ToLowerInvariant();
        if (username.Length is < 1 or > 80 || username == "staff" || username == staffName)
            return (false, "ログインIDは80文字以内で入力してください。スタッフ専用IDは利用できません。", null);
        if (name.Length is < 1 or > 100 || contact.Length > 200)
            return (false, "患者名（100文字以内）と連絡先（200文字以内）を確認してください。", null);
        if (string.IsNullOrWhiteSpace(password) || password.Length > 128 ||
            (!environment.IsDevelopment() && password.Length < 8))
            return (false, environment.IsDevelopment() ? "パスワードを入力してください（128文字以内）。" :
                "公開環境ではパスワードを8文字以上で入力してください（文字種の指定はありません）。", null);
        if (email is not null && (!System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email || email.Length > 254))
            return (false, "メールアドレスの形式を確認してください。", null);
        if (await db.Users.AnyAsync(x => x.Username == username, ct))
            return (false, "このログインIDはすでに使用されています。", null);
        if (email is not null && await db.Users.AnyAsync(x => x.Email == email, ct))
            return (false, "このメールアドレスはすでに登録されています。", null);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var patient = new Patient {Name = name, Contact = contact};
        db.Patients.Add(patient);
        var user = new AppUser {Username = username, Email = email, Role = Roles.Patient, Patient = patient};
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            return (false, "登録に失敗しました。ログインIDかメールアドレスを変更して試してください。", null);
        }
        if (email is not null)
            await SendVerificationAsync(user, ct);
        return (true, "登録が完了しました。ログインしてください。メールを登録した方は認証メールも確認してください。", user);
    }

    public async Task<AppUser?> AuthenticateAsync(string username, string password, CancellationToken ct)
    {
        username = (username ?? "").Trim().ToLowerInvariant();
        if (!environment.IsDevelopment() && username == "staff") return null;
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Username == username && !x.IsDisabled && !x.IsDeleted, ct);
        if (user is null) return null;
        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "");
        return result == PasswordVerificationResult.Failed ? null : user;
    }

    public async Task<bool> VerifyPasswordAsync(int id, string password, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.AppUserId == id && !x.IsDisabled, ct);
        return user is not null && hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "") != PasswordVerificationResult.Failed;
    }

    public async Task<(bool Success, string Message)> ChangePasswordAsync(int id, string current, string password, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.AppUserId == id && !x.IsDisabled, ct);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, current ?? "") == PasswordVerificationResult.Failed)
            return (false, "現在のパスワードが正しくありません。");
        if (!ValidNewPassword(password)) return (false, "新しいパスワードの長さを確認してください。");
        user.PasswordHash = hasher.HashPassword(user, password);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.ResetTokenHash = null; user.ResetTokenExpiresAt = null;
        await db.SaveChangesAsync(ct);
        return (true, "パスワードを変更しました。もう一度ログインしてください。");
    }

    public bool ValidNewPassword(string? password) => !string.IsNullOrWhiteSpace(password) &&
        password.Length <= 128 && (environment.IsDevelopment() || password.Length >= 8);

    public async Task ClosePatientAccountAsync(int id, CancellationToken ct)
    {
        var user = await db.Users.Include(x => x.Patient)
            .FirstOrDefaultAsync(x => x.AppUserId == id && x.Role == Roles.Patient && !x.IsDisabled, ct)
            ?? throw new InvalidOperationException("対象アカウントが見つかりません。");
        if (user.PatientId is null) throw new InvalidOperationException("患者情報が見つかりません。");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await DatabaseLocks.PatientAsync(db, user.PatientId.Value, ct);
        var reservations = await db.Reservations.Where(x => x.PatientId == user.PatientId &&
            x.ReservationStatus == ReservationStatuses.Reserved && x.ReservationDateTime > ClinicClock.Now()).ToListAsync(ct);
        foreach (var item in reservations) item.ReservationStatus = ReservationStatuses.Cancelled;
        var ids = reservations.Select(x => x.ReservationId).ToList();
        var requests = await db.ChangeRequests.Where(x => ids.Contains(x.ReservationId) && x.ApprovalStatus == ApprovalStatuses.Pending).ToListAsync(ct);
        foreach (var req in requests) req.ApprovalStatus = ApprovalStatuses.Withdrawn;
        user.IsDisabled = true;
        user.IsDeleted = true;
        user.Username = $"deleted-user-{user.AppUserId}";
        user.Email = null; user.EmailVerified = false;
        user.VerificationTokenHash = null; user.ResetTokenHash = null;
        user.VerificationTokenExpiresAt = null; user.ResetTokenExpiresAt = null;
        user.PasswordHash = hasher.HashPassword(user, Convert.ToHexString(RandomNumberGenerator.GetBytes(48)));
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        if (user.Patient is not null) { user.Patient.Name = "削除済みユーザー"; user.Patient.Contact = ""; }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }



    public async Task<(bool Success, string Message)> ChangeEmailAsync(int id, string password, string? email, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.AppUserId == id && x.Role == Roles.Patient && !x.IsDisabled && !x.IsDeleted, ct);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "") == PasswordVerificationResult.Failed)
            return (false, "現在のパスワードが正しくありません。");
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        if (email is not null && (!System.Net.Mail.MailAddress.TryCreate(email, out var parsed) || parsed.Address != email || email.Length > 254))
            return (false, "メールアドレスの形式を確認してください。");
        if (email is not null && await db.Users.AnyAsync(x => x.AppUserId != id && x.Email == email, ct))
            return (false, "このメールアドレスは登録できません。");
        user.Email = email; user.EmailVerified = false;
        user.VerificationTokenHash = null; user.VerificationTokenExpiresAt = null;
        user.ResetTokenHash = null; user.ResetTokenExpiresAt = null;
        await db.SaveChangesAsync(ct);
        if (email is not null) await SendVerificationAsync(user, ct);
        return (true, email is null ? "メールアドレスを解除しました。" : "メールアドレスを更新しました。確認メールを受け取ったら認証してください。");
    }

    public async Task ResendVerificationAsync(string address, CancellationToken ct)
    {
        var normalized = (address ?? "").Trim().ToLowerInvariant();
        if (normalized.Length is < 3 or > 254) return;
        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == normalized && !x.EmailVerified &&
            x.Role == Roles.Patient && !x.IsDisabled && !x.IsDeleted, ct);
        if (user is not null) await SendVerificationAsync(user, ct);
    }

    public async Task<(bool Success, string Message)> SetPatientDisabledAsync(int userId, bool disable, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.AppUserId == userId && x.Role == Roles.Patient && !x.IsDeleted, ct);
        if (user is null) return (false, "患者アカウントが見つかりません。");
        if (user.IsDisabled == disable) return (false, "すでに同じ状態です。");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (user.PatientId is int patientId)
        {
            await DatabaseLocks.PatientAsync(db, patientId, ct);
            if (disable)
            {
                var current = await db.Reservations.Where(x => x.PatientId == patientId &&
                    x.ReservationStatus == ReservationStatuses.Reserved && x.ReservationDateTime > ClinicClock.Now()).ToListAsync(ct);
                var ids = current.Select(x => x.ReservationId).ToList();
                foreach (var reservation in current) reservation.ReservationStatus = ReservationStatuses.Cancelled;
                var requests = await db.ChangeRequests.Where(x => ids.Contains(x.ReservationId) &&
                    x.ApprovalStatus == ApprovalStatuses.Pending).ToListAsync(ct);
                foreach (var req in requests) req.ApprovalStatus = ApprovalStatuses.Withdrawn;
            }
        }
        user.IsDisabled = disable;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (true, disable ? "アカウントを停止しました。今後の予約はキャンセルされます。" : "アカウントを再有効化しました。");
    }

    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private string? RecoveryLink(string action, string token)
    {
        var baseUrl = config["PublicBaseUrl"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = environment.IsDevelopment() ? "http://localhost:5000" : null;
        return baseUrl is null ? null : $"{baseUrl}/Account/{action}?token={Uri.EscapeDataString(token)}";
    }

    public async Task SendVerificationAsync(AppUser user, CancellationToken ct)
    {
        if (user.IsDisabled || user.Email is null || user.EmailVerified) return;
        var token = NewToken();
        user.VerificationTokenHash = HashToken(token);
        user.VerificationTokenExpiresAt = ClinicClock.Now().AddHours(24);
        await db.SaveChangesAsync(ct);
        var link = RecoveryLink("VerifyEmail", token);
        if (link is not null)
            await emailService.SendAsync(user.Email, "クリニック予約：メール確認", $"以下のリンクからメールアドレスを確認してください（24時間有効）。\n{link}", ct);
    }

    public async Task<bool> VerifyEmailAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 256) return false;
        var hash = HashToken(token);
        var now = ClinicClock.Now();
        var user = await db.Users.FirstOrDefaultAsync(x => x.VerificationTokenHash == hash &&
            x.VerificationTokenExpiresAt > now && !x.IsDisabled && !x.IsDeleted, ct);
        if (user is null) return false;
        user.EmailVerified = true; user.VerificationTokenHash = null; user.VerificationTokenExpiresAt = null;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task RequestPasswordResetAsync(string email, CancellationToken ct)
    {
        email = (email ?? "").Trim().ToLowerInvariant();
        if (email.Length is < 3 or > 254) return;
        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == email && x.EmailVerified &&
            x.Role == Roles.Patient && !x.IsDisabled && !x.IsDeleted, ct);
        if (user is null) return;
        var token = NewToken();
        user.ResetTokenHash = HashToken(token);
        user.ResetTokenExpiresAt = ClinicClock.Now().AddMinutes(30);
        await db.SaveChangesAsync(ct);
        var link = RecoveryLink("ResetPassword", token);
        if (link is not null)
            await emailService.SendAsync(email, "クリニック予約：パスワード再設定", $"パスワード再設定リンク（30分有効・1回限り）です。\n{link}\n身に覚えがなければ無視してください。", ct);
    }

    public async Task<bool> ResetPasswordAsync(string token, string newPassword, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 256 || !ValidNewPassword(newPassword)) return false;
        var hash = HashToken(token); var now = ClinicClock.Now();
        var id = await db.Users.AsNoTracking().Where(x => x.ResetTokenHash == hash &&
            x.ResetTokenExpiresAt > now && x.Role == Roles.Patient && !x.IsDisabled && !x.IsDeleted)
            .Select(x => x.AppUserId).FirstOrDefaultAsync(ct);
        if (id == 0) return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Claim the token atomically to prevent two concurrent reset requests using it twice.
        var claimed = await db.Users.Where(x => x.AppUserId == id && x.ResetTokenHash == hash &&
            x.ResetTokenExpiresAt > now && !x.IsDisabled && !x.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ResetTokenHash, (string?)null)
                .SetProperty(x => x.ResetTokenExpiresAt, (DateTime?)null), ct);
        if (claimed != 1) return false;
        var user = await db.Users.FirstAsync(x => x.AppUserId == id, ct);
        user.PasswordHash = hasher.HashPassword(user, newPassword);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
