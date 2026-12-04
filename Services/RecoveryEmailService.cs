using System.Net;
using System.Net.Mail;

namespace ClinicReservationSystem.Services;

public interface IRecoveryEmailService
{
    bool IsConfigured { get; }
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

public class RecoveryEmailService(IConfiguration config, IHostEnvironment env,
    ILogger<RecoveryEmailService> logger) : IRecoveryEmailService
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(config["Smtp:Host"]) &&
        !string.IsNullOrWhiteSpace(config["Smtp:From"]);

    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        if (!IsConfigured)
        {
            // Disabled unless the developer explicitly enables logging test links.
            if (env.IsDevelopment() && config.GetValue<bool>("Demo:LogRecoveryLinks"))
                logger.LogWarning("ローカル開発専用: {MessageBody}", body);
            return;
        }
        using var message = new MailMessage(config["Smtp:From"]!, to, subject, body);
        using var client = new SmtpClient(config["Smtp:Host"]!, config.GetValue("Smtp:Port", 587))
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000
        };
        if (!string.IsNullOrWhiteSpace(config["Smtp:User"]))
            client.Credentials = new NetworkCredential(config["Smtp:User"], config["Smtp:Password"]);
        try { await client.SendMailAsync(message, ct); }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            logger.LogError("メール送信に失敗しました。SMTP設定を確認してください。");
        }
    }
}
