using System.Net;
using System.Net.Mail;

namespace Tracker.Services;

public sealed class GmailNotificationSender(IConfiguration configuration)
{
    public async Task SendAsync(string destination, string text, CancellationToken ct)
    {
        var user = configuration["SMTP_USER"];
        var password = configuration["SMTP_PASSWORD"];

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Не заданы SMTP_USER или SMTP_PASSWORD");

        using var message = new MailMessage();
        
        message.From = new MailAddress(configuration["SMTP_FROM"] ?? user);
        message.Subject = "Уведомление баг-трекера";
        message.Body = text;
        message.To.Add(new MailAddress(destination));

        
        var host = configuration["SMTP_HOST"] ?? "smtp.gmail.com";
        var port = configuration.GetValue("SMTP_PORT", 587);

        
        using var smtp = new SmtpClient(host, port);
        
        smtp.EnableSsl = true;
        smtp.Credentials = new NetworkCredential(user, password);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));

        await smtp.SendMailAsync(message, timeout.Token);
    }
}